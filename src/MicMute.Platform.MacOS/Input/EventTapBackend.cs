using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Input;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.MacOS.Native;
using RentADeveloper.ResXLocalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Input;

/// <summary>
/// Global hotkeys via a CGEventTap. Listen-only needs Input Monitoring; blocking hotkeys need an
/// active tap, which needs Accessibility. Single modifiers come from flagsChanged events with the
/// device-dependent left/right flag bits. Also reports physical idle time.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe partial class EventTapBackend : IInputBackend, IIdleService
{
    private const string Source = "EventTap";
    private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string AppServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";

    private const int CGSessionEventTap = 1;
    private const int CGHeadInsertEventTap = 0;
    private const int CGEventTapOptionDefault = 0;
    private const int CGEventTapOptionListenOnly = 1;
    private const int CGKeyboardEventKeycode = 9;
    private const int CGKeyboardEventAutorepeat = 8;
    private const int CGMouseEventButtonNumber = 3;
    private const int CGScrollWheelEventDeltaAxis1 = 11;
    private const int CGScrollWheelEventDeltaAxis2 = 12;
    private const int CGEventSourceUserData = 42;
    private const uint TapDisabledByTimeout = 0xFFFFFFFE;
    private const uint TapDisabledByUserInput = 0xFFFFFFFF;
    public const long InjectedMarker = 0x4D4D4D4D;

    // CGEventType
    private const uint LeftMouseDown = 1, LeftMouseUp = 2, RightMouseDown = 3, RightMouseUp = 4;
    private const uint KeyDown = 10, KeyUp = 11, FlagsChanged = 12, ScrollWheel = 22, OtherMouseDown = 25, OtherMouseUp = 26;

    /// <summary>How often to look for access granted in System Settings; macOS doesn't announce it.</summary>
    private static readonly TimeSpan AccessCheckInterval = TimeSpan.FromSeconds(1);

    private static EventTapBackend? Current;
    private HotkeyEngine? _engine;
    private Thread? _thread;
    private ManualResetEventSlim? _stopping;
    private nint _tap;
    private nint _runLoop;
    private ulong _flags;

    public string Name => Localizer.Current.Get(StringsKeys.input_mac);

    /// <summary>Use an active (blocking) tap; needs Accessibility permission.</summary>
    public bool EnableBlocking { get; set; } = true;

    public InputCapabilities Capabilities => InputCapabilities.ModifierOnly | InputCapabilities.SidedModifiers
        | InputCapabilities.MouseButtons | InputCapabilities.KeyRelease | (EnableBlocking ? InputCapabilities.Suppression : 0);

    public InputBackendStatus Status { get; private set; } = InputBackendStatus.Stopped;

    /// <summary>Kept as a function so it reads in the current language when the language changes.</summary>
    private Func<string>? _statusMessage;

    public string? StatusMessage => _statusMessage?.Invoke();

    public event Action? StatusChanged;

    public static bool HasListenAccess() => CGPreflightListenEventAccess() != 0;

    public static bool HasAccessibility() => AXIsProcessTrusted() != 0;

    /// <summary>
    /// Asks for Input Monitoring, which also lists MicMute in System Settings. macOS only shows its
    /// prompt the first time; after that this does nothing, so open the settings pane as well.
    /// </summary>
    public static void RequestListenAccess() => CGRequestListenEventAccess();

    /// <summary>Asks for Accessibility, with the same limits as <see cref="RequestListenAccess"/>.</summary>
    public static void RequestAccessibility()
    {
        var key = ObjC.NSString("AXTrustedCheckOptionPrompt");
        var dict = ObjC.Send(ObjC.Class("NSDictionary"), ObjC.Sel("dictionaryWithObject:forKey:"), ObjC.Send(ObjC.Class("NSNumber"), ObjC.Sel("numberWithBool:"), 1), key);
        AXIsProcessTrustedWithOptions(dict);
    }

    public void Start(HotkeyEngine engine)
    {
        _engine = engine;
        Current = this;
        var stopping = _stopping = new ManualResetEventSlim();
        _thread = new Thread(() => Run(stopping)) { IsBackground = true, Name = "Event tap" };
        _thread.Start();
    }

    /// <summary>
    /// Keeps a tap running. Access is usually granted while the app is open, so this waits for it
    /// instead of giving up, and replaces a listen-only tap once blocking is allowed.
    /// </summary>
    private void Run(ManualResetEventSlim stopping)
    {
        while (!stopping.IsSet)
        {
            var blocking = EnableBlocking && HasAccessibility();
            if (!blocking && !HasListenAccess())
            {
                SetStatus(InputBackendStatus.NeedsPermission, () => Localizer.Current.Get(StringsKeys.input_mac_needsPermission));
                stopping.Wait(AccessCheckInterval);
            }
            else if (!RunTap(blocking, stopping))
            {
                SetStatus(InputBackendStatus.NeedsPermission, () => Localizer.Current.Get(StringsKeys.input_mac_refused));
                stopping.Wait(AccessCheckInterval);
            }
        }
    }

    /// <summary>Runs a tap until it's stopped or a blocking one can take its place.</summary>
    /// <returns>False if macOS refused the tap.</returns>
    private bool RunTap(bool blocking, ManualResetEventSlim stopping)
    {
        ulong mask = 0;
        foreach (var type in new[] { LeftMouseDown, LeftMouseUp, RightMouseDown, RightMouseUp, KeyDown, KeyUp, FlagsChanged, ScrollWheel, OtherMouseDown, OtherMouseUp })
        {
            mask |= 1UL << (int)type;
        }

        _tap = CGEventTapCreate(CGSessionEventTap, CGHeadInsertEventTap, blocking ? CGEventTapOptionDefault : CGEventTapOptionListenOnly, mask, &TapCallback, 0);
        if (_tap == 0)
        {
            return false;
        }

        var source = ObjC.CFMachPortCreateRunLoopSource(0, _tap, 0);
        var runLoop = _runLoop = ObjC.CFRunLoopGetCurrent();
        ObjC.CFRunLoopAddSource(runLoop, source, ObjC.CommonModes);
        CGEventTapEnable(_tap, 1);
        SetStatus(InputBackendStatus.Running, () => Localizer.Current.Get(blocking ? StringsKeys.input_mac_blocking : StringsKeys.input_mac_passthrough));

        // Only a listen-only tap has something to check for; a blocking one sleeps until Stop.
        var waitsForBlocking = EnableBlocking && !blocking;
        var mode = ObjC.DefaultMode;
        while (!stopping.IsSet && !(waitsForBlocking && HasAccessibility()))
        {
            ObjC.CFRunLoopRunInMode(mode, waitsForBlocking ? AccessCheckInterval.TotalSeconds : double.MaxValue, 0);
        }

        _runLoop = 0;
        CGEventTapEnable(_tap, 0);
        ObjC.CFRunLoopRemoveSource(runLoop, source, ObjC.CommonModes);
        ObjC.CFMachPortInvalidate(_tap);
        ObjC.CFRelease(source);
        ObjC.CFRelease(_tap);
        _tap = 0;
        return true;
    }

    [UnmanagedCallersOnly]
    private static nint TapCallback(nint proxy, uint type, nint cgEvent, nint refcon)
    {
        if (Current is not { } self)
        {
            return cgEvent;
        }

        try
        {
            if (type is TapDisabledByTimeout or TapDisabledByUserInput)
            {
                CGEventTapEnable(self._tap, 1); // macOS disables slow taps; turn it back on
                return cgEvent;
            }
            return self.Handle(type, cgEvent) ? 0 : cgEvent;
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Event tap callback failed", ex);
            return cgEvent;
        }
    }

    /// <returns>True to swallow the event.</returns>
    private bool Handle(uint type, nint cgEvent)
    {
        var engine = _engine;
        if (engine is null)
        {
            return false;
        }

        var injected = CGEventGetIntegerValueField(cgEvent, CGEventSourceUserData) == InjectedMarker;
        if (injected)
        {
            return false;
        }

        switch (type)
        {
            case KeyDown:
            case KeyUp:
                {
                    var key = KeyMaps.FromMacKeyCode((int)CGEventGetIntegerValueField(cgEvent, CGKeyboardEventKeycode));
                    var repeat = CGEventGetIntegerValueField(cgEvent, CGKeyboardEventAutorepeat) != 0;
                    return key != Key.Unknown && engine.Process(new InputEvent(key, type == KeyDown, IsRepeat: repeat, TimestampMs: Environment.TickCount64)).Suppress;
                }
            case FlagsChanged:
                {
                    var key = KeyMaps.FromMacKeyCode((int)CGEventGetIntegerValueField(cgEvent, CGKeyboardEventKeycode));
                    var flags = CGEventGetFlags(cgEvent);
                    var bit = key switch
                    {
                        Key.ShiftLeft => 0x02UL,
                        Key.ShiftRight => 0x04UL,
                        Key.ControlLeft => 0x01UL,
                        Key.ControlRight => 0x2000UL,
                        Key.AltLeft => 0x20UL,
                        Key.AltRight => 0x40UL,
                        Key.MetaLeft => 0x08UL,
                        Key.MetaRight => 0x10UL,
                        Key.CapsLock => 0x10000UL,
                        _ => 0UL,
                    };
                    if (bit == 0)
                    {
                        return false;
                    }

                    var down = (flags & bit) != 0 && (_flags & bit) == 0;
                    var up = (flags & bit) == 0 && (_flags & bit) != 0;
                    _flags = flags;
                    if (!down && !up)
                    {
                        return false;
                    }

                    return engine.Process(new InputEvent(key, down, TimestampMs: Environment.TickCount64)).Suppress;
                }
            case OtherMouseDown:
            case OtherMouseUp:
            case LeftMouseDown:
            case LeftMouseUp:
            case RightMouseDown:
            case RightMouseUp:
                {
                    var button = KeyMaps.FromMacMouseButton((int)CGEventGetIntegerValueField(cgEvent, CGMouseEventButtonNumber));
                    var down = type is LeftMouseDown or RightMouseDown or OtherMouseDown;
                    return button != Key.Unknown && engine.Process(new InputEvent(button, down, TimestampMs: Environment.TickCount64)).Suppress;
                }
            case ScrollWheel:
                {
                    var vertical = CGEventGetIntegerValueField(cgEvent, CGScrollWheelEventDeltaAxis1);
                    var horizontal = CGEventGetIntegerValueField(cgEvent, CGScrollWheelEventDeltaAxis2);
                    var key = vertical > 0 ? Key.WheelUp : vertical < 0 ? Key.WheelDown : horizontal > 0 ? Key.WheelLeft : horizontal < 0 ? Key.WheelRight : Key.Unknown;
                    return key != Key.Unknown && engine.Process(new InputEvent(key, true)).Suppress;
                }
        }
        return false;
    }

    public TimeSpan? GetIdleTime() => TimeSpan.FromSeconds(CGEventSourceSecondsSinceLastEventType(1 /* HIDSystemState */, uint.MaxValue));

    public void Stop()
    {
        _stopping?.Set();
        if (_runLoop is var runLoop and not 0)
        {
            ObjC.CFRunLoopStop(runLoop);
        }

        _engine?.ReleaseAll();
        SetStatus(InputBackendStatus.Stopped, null);
    }

    public void Dispose() => Stop();

    private void SetStatus(InputBackendStatus status, Func<string>? message)
    {
        if (status == Status && message?.Invoke() == StatusMessage)
        {
            return; // still waiting for access
        }

        Status = status;
        _statusMessage = message;
        if (message is not null)
        {
            Log.Info(Source, message());
        }

        StatusChanged?.Invoke();
    }

    [LibraryImport(CG)] private static partial nint CGEventTapCreate(int tap, int place, int options, ulong mask, delegate* unmanaged<nint, uint, nint, nint, nint> callback, nint refcon);
    [LibraryImport(CG)] private static partial void CGEventTapEnable(nint tap, byte enable);
    [LibraryImport(CG)] private static partial long CGEventGetIntegerValueField(nint cgEvent, int field);
    [LibraryImport(CG)] private static partial ulong CGEventGetFlags(nint cgEvent);
    [LibraryImport(CG)] private static partial double CGEventSourceSecondsSinceLastEventType(int stateId, uint eventType);
    [LibraryImport(CG)] private static partial byte CGPreflightListenEventAccess();
    [LibraryImport(CG)] private static partial byte CGRequestListenEventAccess();
    [LibraryImport(AppServices)] private static partial byte AXIsProcessTrusted();
    [LibraryImport(AppServices)] private static partial byte AXIsProcessTrustedWithOptions(nint options);
}