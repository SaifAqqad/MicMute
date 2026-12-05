using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Input;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Windows.Native;
using RentADeveloper.ResXLocalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Input;

/// <summary>
/// Global hotkeys through WH_KEYBOARD_LL / WH_MOUSE_LL (the same mechanism AutoHotkey uses), on a
/// dedicated thread with its own message loop. Supports blocking, single modifiers, L/R modifiers,
/// mouse buttons, and AutoHotkey's menu-mask key so a blocked Win/Alt hotkey doesn't open the
/// Start menu or menu bar. Also measures physical idle time.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class LowLevelHookBackend : IInputBackend, IIdleService
{
    private const string Source = "Hook";
    private const ushort MenuMaskVk = 0xE8; // unassigned VK, as AutoHotkey v2 uses

    private static LowLevelHookBackend? Current;
    private HotkeyEngine? _engine;
    private Thread? _thread;
    private uint _threadId;
    private nint _keyboardHook;
    private nint _mouseHook;
    private long _lastPhysicalInput = (long)GetTickCount64();

    public string Name => Localizer.Current.Get(StringsKeys.input_windows);

    public InputCapabilities Capabilities => InputCapabilities.All;

    public InputBackendStatus Status { get; private set; } = InputBackendStatus.Stopped;

    /// <summary>Kept as a function so it reads in the current language when the language changes.</summary>
    private Func<string>? _statusMessage;

    public string? StatusMessage => _statusMessage?.Invoke();

    public event Action? StatusChanged;

    public void Start(HotkeyEngine engine)
    {
        _engine = engine;
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = "Input hook", Priority = ThreadPriority.Highest };
        _thread.Start();
        ready.Wait(TimeSpan.FromSeconds(5));
    }

    private void Run(ManualResetEventSlim ready)
    {
        _threadId = GetCurrentThreadId();
        var module = GetModuleHandleW(null);
        Current = this;
        unsafe
        {
            // Static function pointers (NativeAOT-friendly); one hook instance per process.
            _keyboardHook = SetWindowsHookExW(WH_KEYBOARD_LL, (nint)(delegate* unmanaged<int, nint, nint, nint>)&KeyboardHook, module, 0);
            _mouseHook = SetWindowsHookExW(WH_MOUSE_LL, (nint)(delegate* unmanaged<int, nint, nint, nint>)&MouseHook, module, 0);
        }
        if (_keyboardHook == 0 || _mouseHook == 0)
        {
            Status = InputBackendStatus.Failed;
            var error = Marshal.GetLastPInvokeError();
            _statusMessage = () => Localizer.Current.Get(StringsKeys.input_windows_failed, MessageArguments.FromValues(error));
            Log.Info(Source, $"SetWindowsHookEx failed ({error})");
        }
        else
        {
            Status = InputBackendStatus.Running;
            _statusMessage = () => Localizer.Current.Get(StringsKeys.input_windows_running);
            Log.Info(Source, "Listening for global hotkeys");
        }

        StatusChanged?.Invoke();
        ready.Set();

        while (GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(msg);
            DispatchMessageW(msg);
        }

        UnhookWindowsHookEx(_keyboardHook);
        UnhookWindowsHookEx(_mouseHook);
    }

    [UnmanagedCallersOnly]
    private static nint KeyboardHook(int code, nint wParam, nint lParam) =>
        Current is { } self ? self.KeyboardProc(code, wParam, lParam) : CallNextHookEx(0, code, wParam, lParam);

    [UnmanagedCallersOnly]
    private static nint MouseHook(int code, nint wParam, nint lParam) =>
        Current is { } self ? self.MouseProc(code, wParam, lParam) : CallNextHookEx(0, code, wParam, lParam);

    private unsafe nint KeyboardProc(int code, nint wParam, nint lParam)
    {
        if (code != HC_ACTION || _engine is null)
        {
            return CallNextHookEx(0, code, wParam, lParam);
        }

        var data = (KBDLLHOOKSTRUCT*)lParam;
        var injected = (data->flags & LLKHF_INJECTED) != 0;
        if (data->dwExtraInfo == InjectedMarker)
        {
            return CallNextHookEx(0, code, wParam, lParam);
        }

        if (!injected)
        {
            Interlocked.Exchange(ref _lastPhysicalInput, (long)GetTickCount64());
        }

        var isDown = (data->flags & LLKHF_UP) == 0;
        var key = MapKey(data->vkCode, data->scanCode, (data->flags & LLKHF_EXTENDED) != 0);
        var result = _engine.Process(new InputEvent(key, isDown, IsInjected: injected, TimestampMs: data->time));

        if (result.SendMenuMask)
        {
            SendKeyTap(MenuMaskVk);
        }

        return result.Suppress ? 1 : CallNextHookEx(0, code, wParam, lParam);
    }

    /// <summary>Physical key from the scan code (layout-independent), falling back to the VK.</summary>
    private static Key MapKey(uint vk, uint scan, bool extended)
    {
        // Some keys share scan codes or report odd ones; trust the VK for these.
        switch (vk)
        {
            case 0xA0: return Key.ShiftLeft;
            case 0xA1: return Key.ShiftRight;
            case 0xA2: return Key.ControlLeft;
            case 0xA3: return Key.ControlRight;
            case 0xA4: return Key.AltLeft;
            case 0xA5: return Key.AltRight;
            case 0x5B: return Key.MetaLeft;
            case 0x5C: return Key.MetaRight;
            case 0x13: return Key.Pause;
            case 0x90: return Key.NumLock;
            case 0x2C: return Key.PrintScreen;
        }
        if (vk is >= 0xA6 and <= 0xB7)
        {
            return KeyMaps.FromWindowsVirtualKey((int)vk); // media / browser keys
        }

        var key = KeyMaps.FromScanCode((int)scan | (extended ? 0x100 : 0));
        return key != Key.Unknown ? key : KeyMaps.FromWindowsVirtualKey((int)vk);
    }

    private unsafe nint MouseProc(int code, nint wParam, nint lParam)
    {
        if (code != HC_ACTION || _engine is null)
        {
            return CallNextHookEx(0, code, wParam, lParam);
        }

        var data = (MSLLHOOKSTRUCT*)lParam;
        var injected = (data->flags & LLMHF_INJECTED) != 0;
        if (!injected)
        {
            Interlocked.Exchange(ref _lastPhysicalInput, (long)GetTickCount64());
        }

        var message = (uint)wParam;
        var high = (short)(data->mouseData >> 16);
        var (key, down) = message switch
        {
            WM_LBUTTONDOWN => (Key.MouseLeft, true),
            WM_LBUTTONUP => (Key.MouseLeft, false),
            WM_RBUTTONDOWN => (Key.MouseRight, true),
            WM_RBUTTONUP => (Key.MouseRight, false),
            WM_MBUTTONDOWN => (Key.MouseMiddle, true),
            WM_MBUTTONUP => (Key.MouseMiddle, false),
            WM_XBUTTONDOWN => (high == 1 ? Key.MouseX1 : Key.MouseX2, true),
            WM_XBUTTONUP => (high == 1 ? Key.MouseX1 : Key.MouseX2, false),
            WM_MOUSEWHEEL => (high > 0 ? Key.WheelUp : Key.WheelDown, true),
            WM_MOUSEHWHEEL => (high > 0 ? Key.WheelRight : Key.WheelLeft, true),
            _ => (Key.Unknown, false),
        };
        if (key == Key.Unknown)
        {
            return CallNextHookEx(0, code, wParam, lParam);
        }

        var result = _engine.Process(new InputEvent(key, down, IsInjected: injected, TimestampMs: data->time));
        return result.Suppress ? 1 : CallNextHookEx(0, code, wParam, lParam);
    }

    public TimeSpan? GetIdleTime() =>
        TimeSpan.FromMilliseconds((long)GetTickCount64() - Interlocked.Read(ref _lastPhysicalInput));

    public void Stop()
    {
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
        }

        _thread?.Join(1000);
        _threadId = 0;
        _engine?.ReleaseAll();
        Status = InputBackendStatus.Stopped;
        StatusChanged?.Invoke();
    }

    public void Dispose() => Stop();
}