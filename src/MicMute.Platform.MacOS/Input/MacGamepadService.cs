using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;
using MicMute.Platform.MacOS.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.MacOS.Native.IOKitHid;

namespace MicMute.Platform.MacOS.Input;

/// <summary>
/// Reads game controllers through the IOKit HID Manager on a run loop of its own. Controllers
/// don't need the Input Monitoring permission that keyboards do, and they're never seized, so
/// games keep every button. PlayStation controllers are also read from their raw reports, which
/// keep working after a game or Steam switches them to full Bluetooth reports.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe class MacGamepadService : IGamepadService
{
    private const string Source = "Gamepads";
    private const int ReportBufferSize = 128;

    private readonly Lock _lock = new();
    private readonly Dictionary<nint, MacPad> _pads = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<Key> _pressed = [];
    private HotkeyEngine? _engine;
    private Thread? _thread;
    private nint _runLoop;
    private GCHandle _self;
    private int _nextId;
    private volatile bool _running;

    public bool IsRunning => _running;

    public IReadOnlyList<GamepadInfo> Connected
    {
        get
        {
            lock (_lock)
            {
                return [.. _pads.Values.Select(p => p.State.Info).OrderBy(i => i.Id)];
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
        _self = GCHandle.Alloc(this);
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
        if (_runLoop != 0)
        {
            ObjC.CFRunLoopStop(_runLoop);
        }

        _thread?.Join(2000);
        _thread = null;
        if (_self.IsAllocated)
        {
            _self.Free();
        }

        Log.Info(Source, "Stopped reading game controllers");
    }

    public void Dispose() => Stop();

    private void Run(ManualResetEventSlim ready)
    {
        var manager = IOHIDManagerCreate(0, kIOHIDOptionsTypeNone);
        var matching = CFArrayCreateMutable(0, 0, ArrayCallbacks);
        foreach (var usage in new[] { 0x04, 0x05, 0x08 }) // joystick, gamepad, multi-axis controller
        {
            var dict = CFDictionaryCreateMutable(0, 0, DictionaryKeyCallbacks, DictionaryValueCallbacks);
            SetInt(dict, "DeviceUsagePage", 0x01);
            SetInt(dict, "DeviceUsage", usage);
            CFArrayAppendValue(matching, dict);
            ObjC.CFRelease(dict);
        }

        IOHIDManagerSetDeviceMatchingMultiple(manager, matching);
        ObjC.CFRelease(matching);

        var context = GCHandle.ToIntPtr(_self);
        IOHIDManagerRegisterDeviceMatchingCallback(manager, &OnDeviceMatched, context);
        IOHIDManagerRegisterDeviceRemovalCallback(manager, &OnDeviceRemoved, context);
        IOHIDManagerRegisterInputValueCallback(manager, &OnValue, context);

        _runLoop = ObjC.CFRunLoopGetCurrent();
        var mode = ObjC.DefaultMode;
        IOHIDManagerScheduleWithRunLoop(manager, _runLoop, mode);
        var opened = IOHIDManagerOpen(manager, kIOHIDOptionsTypeNone);
        if (opened != 0)
        {
            Log.Warn(Source, $"Can't open the HID manager (0x{opened:x8}); controllers won't be read");
        }

        ready.Set();
        while (_running)
        {
            ObjC.CFRunLoopRunInMode(mode, 1.0, 0);
        }

        IOHIDManagerUnscheduleFromRunLoop(manager, _runLoop, mode);
        IOHIDManagerClose(manager, kIOHIDOptionsTypeNone);
        ObjC.CFRelease(manager);
        _runLoop = 0;

        List<MacPad> pads;
        lock (_lock)
        {
            pads = [.. _pads.Values];
            _pads.Clear();
        }

        foreach (var pad in pads)
        {
            pad.State.Disconnect();
            pad.Dispose();
        }
    }

    private static void SetInt(nint dict, string key, int value)
    {
        var name = ObjC.CFString(key);
        var number = Number(value);
        CFDictionarySetValue(dict, name, number);
        ObjC.CFRelease(number);
        ObjC.CFRelease(name);
    }

    private static MacGamepadService? From(nint context) =>
        context == 0 ? null : GCHandle.FromIntPtr(context).Target as MacGamepadService;

    [UnmanagedCallersOnly]
    private static void OnDeviceMatched(nint context, int result, nint sender, nint device)
    {
        try
        {
            From(context)?.Add(device, context);
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Opening a controller failed", ex);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnDeviceRemoved(nint context, int result, nint sender, nint device)
    {
        try
        {
            From(context)?.Remove(device);
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Closing a controller failed", ex);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnValue(nint context, int result, nint sender, nint value)
    {
        try
        {
            From(context)?.OnValue(value);
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Controller input handling failed", ex);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnReport(nint context, int result, nint sender, int type, uint reportId, byte* report, nint length)
    {
        try
        {
            From(context)?.OnReport(sender, reportId, report, (int)length);
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Controller report handling failed", ex);
        }
    }

    private void Add(nint device, nint context)
    {
        if (_engine is not { } engine)
        {
            return;
        }

        lock (_lock)
        {
            if (_pads.ContainsKey(device))
            {
                return;
            }
        }

        var vendor = IntProperty(device, "VendorID");
        var product = IntProperty(device, "ProductID");
        if (vendor == GamepadMaps.VendorValve && product == GamepadMaps.ProductSteamVirtual)
        {
            return;
        }

        var info = new GamepadInfo(
            Interlocked.Increment(ref _nextId),
            GamepadMaps.FriendlyName(vendor, product, StringProperty(device, "Product")),
            vendor != 0 ? GamepadMaps.HardwareId(vendor, product) : null,
            GamepadMaps.LayoutFor(vendor));
        var pad = new MacPad(device, new GamepadState(info, engine), PlayStationReports.IsDualSense(vendor, product));
        if (vendor == GamepadMaps.VendorSony)
        {
            pad.ReportBuffer = (byte*)NativeMemory.Alloc(ReportBufferSize);
            IOHIDDeviceRegisterInputReportCallback(device, pad.ReportBuffer, ReportBufferSize, &OnReport, context);
        }

        lock (_lock)
        {
            _pads[device] = pad;
        }

        Log.Info(Source, $"Connected: {info.Name} ({info.HardwareId ?? "no ID"}, {info.Layout})");
        DevicesChanged?.Invoke();
    }

    private void Remove(nint device)
    {
        MacPad? pad;
        lock (_lock)
        {
            if (!_pads.Remove(device, out pad))
            {
                return;
            }
        }

        pad.State.Disconnect();
        pad.Dispose();
        Log.Info(Source, $"Disconnected: {pad.State.Info.Name}");
        DevicesChanged?.Invoke();
    }

    private void OnValue(nint value)
    {
        var element = IOHIDValueGetElement(value);
        MacPad? pad;
        lock (_lock)
        {
            _pads.TryGetValue(IOHIDElementGetDevice(element), out pad);
        }

        if (pad is null)
        {
            return;
        }

        var page = IOHIDElementGetUsagePage(element);
        var usage = IOHIDElementGetUsage(element);
        var number = (int)IOHIDValueGetIntegerValue(value);
        var now = _clock.ElapsedMilliseconds;
        switch (page, usage)
        {
            case (0x09, _):
                pad.State.Set(GamepadMaps.FromHidButton((int)usage, pad.State.Info.Layout), number != 0, now);
                break;
            case (0x01, 0x39): // hat switch
                var min = (int)IOHIDElementGetLogicalMin(element);
                pad.State.SetHat(number >= min && number <= min + 7 ? number - min : -1, now);
                break;
            case (0x02, 0xc5): // brake: Xbox left trigger over Bluetooth
                pad.State.SetAnalog(Key.GamepadLeftTrigger, Normalize(element, number), now);
                break;
            case (0x02, 0xc4): // accelerator: right trigger
                pad.State.SetAnalog(Key.GamepadRightTrigger, Normalize(element, number), now);
                break;
        }
    }

    private void OnReport(nint device, uint reportId, byte* report, int length)
    {
        MacPad? pad;
        lock (_lock)
        {
            _pads.TryGetValue(device, out pad);
        }

        if (pad is null || length <= 0)
        {
            return;
        }

        // The reports' byte positions count the report ID; put it in front if the buffer lacks it.
        Span<byte> bytes = stackalloc byte[length + 1];
        var raw = new ReadOnlySpan<byte>(report, length);
        if (raw[0] != reportId)
        {
            bytes[0] = (byte)reportId;
            raw.CopyTo(bytes[1..]);
        }
        else
        {
            bytes = bytes[..length];
            raw.CopyTo(bytes);
        }

        _pressed.Clear();
        if (PlayStationReports.TryRead(bytes, pad.DualSense, _pressed, out var hat))
        {
            var now = _clock.ElapsedMilliseconds;
            pad.State.SetAll(_pressed, GamepadMaps.AllButtons, now);
            pad.State.SetHat(hat, now);
        }
    }

    private static double Normalize(nint element, int value)
    {
        var min = (int)IOHIDElementGetLogicalMin(element);
        var max = (int)IOHIDElementGetLogicalMax(element);
        return max > min ? Math.Clamp((value - min) / (double)(max - min), 0, 1) : 0;
    }
}