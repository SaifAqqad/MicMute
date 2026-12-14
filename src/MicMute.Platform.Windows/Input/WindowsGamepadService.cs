using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;
using MicMute.Platform.Windows.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Native.GamepadNative;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Input;

/// <summary>
/// Reads game controllers in the background: Xbox and other XInput controllers through XInput,
/// everything else (PlayStation, Nintendo, generic) through Raw Input HID reports. XInput
/// controllers also show up as HID devices; those are left to XInput.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowsGamepadService : IGamepadService
{
    private const string Source = "Gamepads";
    private const string ClassName = "MicMuteGamepads";
    private const nuint PollTimer = 1;
    private const uint PollMs = 16;
    private const int XInputSlots = 4;
    private const int XInputScanMs = 1000;
    private const uint ErrorNotConnected = 1167;

    private static WindowsGamepadService? Current;
    private static readonly IReadOnlyList<Key> XInputButtons = [.. GamepadMaps.FromXInput(0xffff)];

    private readonly Lock _lock = new();
    private readonly Dictionary<nint, HidPad?> _hid = [];
    private readonly XInputPad?[] _xinput = new XInputPad?[XInputSlots];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<Key> _pressed = [];
    private HotkeyEngine? _engine;
    private Thread? _thread;
    private uint _threadId;
    private nint _hwnd;
    private int _nextId;
    private long _nextScanMs;
    private delegate* unmanaged<uint, XINPUT_STATE*, uint> _getState;
    private delegate* unmanaged<uint, uint, uint, XINPUT_CAPABILITIES_EX*, uint> _getCapabilities;
    private volatile bool _running;

    public bool IsRunning => _running;

    public IReadOnlyList<GamepadInfo> Connected
    {
        get
        {
            lock (_lock)
            {
                return [.. _xinput.OfType<XInputPad>().Select(p => p.State.Info)
                    .Concat(_hid.Values.OfType<HidPad>().Select(p => p.State.Info))
                    .OrderBy(i => i.Id)];
            }
        }
    }

    public event Action? DevicesChanged;

    public void Start(HotkeyEngine engine)
    {
        if (_running)
        {
            return;
        }

        _engine = engine;
        _running = true;
        Current = this;
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = "Gamepads" };
        _thread.Start();
        ready.Wait(TimeSpan.FromSeconds(5));
        Log.Info(Source, $"Reading game controllers: {Connected.Count} connected");
        DevicesChanged?.Invoke();
    }

    public void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
        _thread?.Join(2000);
        _thread = null;
        Log.Info(Source, "Stopped reading game controllers");
    }

    public void Dispose() => Stop();

    private void Run(ManualResetEventSlim ready)
    {
        _threadId = GetCurrentThreadId();
        var instance = GetModuleHandleW(null);
        var className = Marshal.StringToHGlobalUni(ClassName);
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WndProcStatic,
            hInstance = instance,
            lpszClassName = className,
        };
        RegisterClassExW(wc); // fails harmlessly when started a second time
        _hwnd = CreateWindowExW(0, ClassName, "MicMute gamepads", 0, 0, 0, 0, 0, HWND_MESSAGE, 0, instance, 0);

        LoadXInput();
        var devices = stackalloc RAWINPUTDEVICE[2];
        devices[0] = new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x04, Flags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, Target = _hwnd }; // joystick
        devices[1] = new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x05, Flags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, Target = _hwnd }; // gamepad
        if (!RegisterRawInputDevices(devices, 2, (uint)sizeof(RAWINPUTDEVICE)))
        {
            Log.Warn(Source, $"Can't read HID controllers (error {Marshal.GetLastPInvokeError()}); XInput controllers still work");
        }

        PollXInput(scan: true);
        SetTimer(_hwnd, PollTimer, PollMs, 0);
        ready.Set();

        while (GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(msg);
            DispatchMessageW(msg);
        }

        KillTimer(_hwnd, PollTimer);
        devices[0] = devices[0] with { Flags = RIDEV_REMOVE, Target = 0 };
        devices[1] = devices[1] with { Flags = RIDEV_REMOVE, Target = 0 };
        RegisterRawInputDevices(devices, 2, (uint)sizeof(RAWINPUTDEVICE));
        DestroyWindow(_hwnd);
        _hwnd = 0;
        Marshal.FreeHGlobal(className);

        List<GamepadState> states;
        lock (_lock)
        {
            states = [.. _xinput.OfType<XInputPad>().Select(p => p.State), .. _hid.Values.OfType<HidPad>().Select(p => p.State)];
            foreach (var pad in _hid.Values)
            {
                pad?.Dispose();
            }

            _hid.Clear();
            Array.Clear(_xinput);
        }

        foreach (var state in states)
        {
            state.Disconnect();
        }
    }

    [UnmanagedCallersOnly]
    private static nint WndProcStatic(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        try
        {
            if (Current is { } service)
            {
                switch (msg)
                {
                    case WM_INPUT:
                        service.OnInput(lParam);
                        break;
                    case WM_INPUT_DEVICE_CHANGE when wParam == GIDC_ARRIVAL:
                        service.AddHid(lParam);
                        break;
                    case WM_INPUT_DEVICE_CHANGE when wParam == GIDC_REMOVAL:
                        service.RemoveHid(lParam);
                        break;
                    case WM_TIMER:
                        service.PollXInput(scan: false);
                        return 0;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Controller input handling failed", ex);
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private long Now => _clock.ElapsedMilliseconds;

    // ------------------------------------------------------------------ XInput

    private void LoadXInput()
    {
        if (!NativeLibrary.TryLoad("xinput1_4.dll", out var module) && !NativeLibrary.TryLoad("xinput9_1_0.dll", out module))
        {
            Log.Warn(Source, "XInput isn't available; Xbox controllers are read as HID devices");
            return;
        }

        // XInputGetStateEx (ordinal 100) also reports the Guide button.
        var getState = GetProcAddress(module, 100);
        _getState = (delegate* unmanaged<uint, XINPUT_STATE*, uint>)(getState != 0 ? getState : NativeLibrary.GetExport(module, "XInputGetState"));
        _getCapabilities = (delegate* unmanaged<uint, uint, uint, XINPUT_CAPABILITIES_EX*, uint>)GetProcAddress(module, 108);
    }

    /// <summary>
    /// Reads every connected slot. Empty slots are slow to ask, so they're checked once a second
    /// (<paramref name="scan"/> forces it).
    /// </summary>
    private void PollXInput(bool scan)
    {
        if (_getState is null || _engine is not { } engine)
        {
            return;
        }

        var now = Now;
        scan |= now >= _nextScanMs;
        if (scan)
        {
            _nextScanMs = now + XInputScanMs;
        }

        var changed = false;
        for (uint slot = 0; slot < XInputSlots; slot++)
        {
            var pad = _xinput[slot];
            if (pad is null && !scan)
            {
                continue;
            }

            XINPUT_STATE state;
            var result = _getState(slot, &state);
            if (result != ERROR_SUCCESS)
            {
                if (pad is not null && result == ErrorNotConnected)
                {
                    lock (_lock)
                    {
                        _xinput[slot] = null;
                    }

                    pad.State.Disconnect();
                    Log.Info(Source, $"Disconnected: {pad.State.Info.Name}");
                    changed = true;
                }

                continue;
            }

            if (pad is null)
            {
                pad = new XInputPad(new GamepadState(DescribeXInput(slot), engine));
                lock (_lock)
                {
                    _xinput[slot] = pad;
                }

                Log.Info(Source, $"Connected: {pad.State.Info.Name} ({pad.State.Info.HardwareId ?? "no ID"}) in XInput slot {slot}");
                changed = true;
            }
            else if (pad.Packet == state.PacketNumber)
            {
                continue;
            }

            pad.Packet = state.PacketNumber;
            pad.State.SetAll(GamepadMaps.FromXInput(state.Gamepad.Buttons), XInputButtons, now);
            pad.State.SetAnalog(Key.GamepadLeftTrigger, state.Gamepad.LeftTrigger / 255.0, now);
            pad.State.SetAnalog(Key.GamepadRightTrigger, state.Gamepad.RightTrigger / 255.0, now);
        }

        if (changed)
        {
            DevicesChanged?.Invoke();
        }
    }

    private GamepadInfo DescribeXInput(uint slot)
    {
        XINPUT_CAPABILITIES_EX caps = default;
        int vendor = 0, product = 0;
        if (_getCapabilities is not null && _getCapabilities(1, slot, 0, &caps) == ERROR_SUCCESS)
        {
            vendor = caps.VendorId;
            product = caps.ProductId;
        }

        return new GamepadInfo(
            Interlocked.Increment(ref _nextId),
            GamepadMaps.FriendlyName(vendor, product, "Xbox Controller"),
            vendor != 0 ? GamepadMaps.HardwareId(vendor, product) : null,
            GamepadLayout.Xbox); // XInput only speaks Xbox buttons, whoever made the controller
    }

    // ------------------------------------------------------------------ HID (Raw Input)

    private void AddHid(nint device)
    {
        if (_engine is not { } engine)
        {
            return;
        }

        lock (_lock)
        {
            if (_hid.ContainsKey(device))
            {
                return;
            }
        }

        var pad = HidPad.TryOpen(device, engine, () => Interlocked.Increment(ref _nextId));
        lock (_lock)
        {
            _hid[device] = pad; // null too, so a device that isn't a controller is looked at once
        }

        if (pad is not null)
        {
            Log.Info(Source, $"Connected: {pad.State.Info.Name} ({pad.State.Info.HardwareId ?? "no ID"}, {pad.State.Info.Layout})");
            DevicesChanged?.Invoke();
        }
    }

    private void RemoveHid(nint device)
    {
        HidPad? pad;
        lock (_lock)
        {
            if (!_hid.Remove(device, out pad))
            {
                return;
            }
        }

        if (pad is not null)
        {
            pad.State.Disconnect();
            pad.Dispose();
            Log.Info(Source, $"Disconnected: {pad.State.Info.Name}");
            DevicesChanged?.Invoke();
        }
    }

    private void OnInput(nint handle)
    {
        uint size = 0;
        var headerSize = (uint)sizeof(RAWINPUTHEADER);
        if (GetRawInputData(handle, RID_INPUT, null, &size, headerSize) != 0 || size == 0 || size > 8192)
        {
            return;
        }

        var buffer = stackalloc byte[(int)size];
        if (GetRawInputData(handle, RID_INPUT, buffer, &size, headerSize) != size)
        {
            return;
        }

        var header = (RAWINPUTHEADER*)buffer;
        if (header->Type != RIM_TYPEHID)
        {
            return;
        }

        if (!_hid.TryGetValue(header->Device, out var pad))
        {
            AddHid(header->Device); // input can arrive before the arrival notice
            _hid.TryGetValue(header->Device, out pad);
        }

        if (pad is null)
        {
            return;
        }

        // RAWHID: report size, report count, then the reports.
        var hid = buffer + headerSize;
        var reportSize = *(uint*)hid;
        var count = *(uint*)(hid + 4);
        var reports = hid + 8;
        if (reportSize == 0 || headerSize + 8 + (reportSize * count) > size)
        {
            return;
        }

        for (var i = 0; i < count; i++)
        {
            _pressed.Clear();
            pad.Read(reports + (i * reportSize), reportSize, _pressed, Now);
        }
    }
}