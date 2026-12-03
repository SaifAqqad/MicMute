using System.Runtime.InteropServices;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;

namespace MicMute.Platform.Linux.Input;

/// <summary>
/// X11 sessions: XInput2 raw key/button events on the root window. Needs no permissions. Raw events
/// can't be blocked, so hotkeys act as passthrough (use Direct input with access for blocking).
/// </summary>
public sealed unsafe partial class X11InputBackend : IInputBackend, IIdleService
{
    private const string Source = "X11";
    private const string X11Lib = "libX11.so.6";
    private const string XiLib = "libXi.so.6";

    private const int GenericEvent = 35;
    private const int XI_RawKeyPress = 13;
    private const int XI_RawKeyRelease = 14;
    private const int XI_RawButtonPress = 15;
    private const int XI_RawButtonRelease = 16;
    private const int XI_RawMotion = 17;
    private const int XIAllMasterDevices = 1;

    private HotkeyEngine? _engine;
    private Thread? _thread;
    private volatile bool _stop;
    private long _lastInput = Environment.TickCount64;

    public string Name => "X11";

    public InputCapabilities Capabilities =>
        InputCapabilities.ModifierOnly | InputCapabilities.SidedModifiers | InputCapabilities.MouseButtons | InputCapabilities.KeyRelease;

    public InputBackendStatus Status { get; private set; } = InputBackendStatus.Stopped;

    public string? StatusMessage { get; private set; }

    public event Action? StatusChanged;

    public static bool IsAvailable() =>
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) && NativeLibrary.TryLoad(XiLib, out _);

    public void Start(HotkeyEngine engine)
    {
        _engine = engine;
        _stop = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "X11 input", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    private void Run()
    {
        nint display = 0;
        try
        {
            XInitThreads();
            display = XOpenDisplay(0);
            if (display == 0)
            {
                SetStatus(InputBackendStatus.Failed, "Can't open the X display.");
                return;
            }

            int opcode, firstEvent, firstError;
            if (XQueryExtension(display, "XInputExtension", &opcode, &firstEvent, &firstError) == 0)
            {
                SetStatus(InputBackendStatus.Failed, "The X server has no XInput extension.");
                return;
            }

            var maskBytes = stackalloc byte[4];
            maskBytes[XI_RawKeyPress / 8] |= 1 << (XI_RawKeyPress % 8);
            maskBytes[XI_RawKeyRelease / 8] |= 1 << (XI_RawKeyRelease % 8);
            maskBytes[XI_RawButtonPress / 8] |= 1 << (XI_RawButtonPress % 8);
            maskBytes[XI_RawButtonRelease / 8] |= 1 << (XI_RawButtonRelease % 8);
            maskBytes[XI_RawMotion / 8] |= 1 << (XI_RawMotion % 8);
            var mask = new XIEventMask { deviceid = XIAllMasterDevices, mask_len = 4, mask = maskBytes };
            XISelectEvents(display, XDefaultRootWindow(display), &mask, 1);
            XFlush(display);
            SetStatus(InputBackendStatus.Running, "Listening for X11 input");

            var fd = XConnectionNumber(display);
            var ev = stackalloc byte[192]; // XEvent union
            while (!_stop)
            {
                if (XPending(display) == 0)
                {
                    var pfd = new LibC.pollfd { fd = fd, events = LibC.POLLIN };
                    LibC.poll(&pfd, 1, 250);
                    continue;
                }

                XNextEvent(display, ev);
                var cookie = (XGenericEventCookie*)ev;
                if (cookie->type != GenericEvent || cookie->extension != opcode || XGetEventData(display, cookie) == 0)
                    continue;
                try
                {
                    var raw = (XIRawEvent*)cookie->data;
                    Handle(cookie->evtype, raw->detail, raw->flags);
                }
                finally
                {
                    XFreeEventData(display, cookie);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(Source, "X11 input failed", ex);
            SetStatus(InputBackendStatus.Failed, ex.Message);
        }
        finally
        {
            if (display != 0)
                XCloseDisplay(display);
        }
    }

    private void Handle(int type, int detail, int flags)
    {
        Interlocked.Exchange(ref _lastInput, Environment.TickCount64);
        var engine = _engine;
        if (engine is null)
            return;

        switch (type)
        {
            case XI_RawKeyPress:
            case XI_RawKeyRelease:
                var key = KeyMaps.FromX11KeyCode(detail);
                if (key != Key.Unknown)
                    engine.Process(new InputEvent(key, type == XI_RawKeyPress, IsRepeat: (flags & 0x10000) != 0, TimestampMs: Environment.TickCount64));
                break;
            case XI_RawButtonPress:
            case XI_RawButtonRelease:
                var button = detail switch
                {
                    1 => Key.MouseLeft,
                    2 => Key.MouseMiddle,
                    3 => Key.MouseRight,
                    4 => Key.WheelUp,
                    5 => Key.WheelDown,
                    6 => Key.WheelLeft,
                    7 => Key.WheelRight,
                    8 => Key.MouseX1,
                    9 => Key.MouseX2,
                    _ => Key.Unknown,
                };
                if (button == Key.Unknown || (KeyInfo.IsWheel(button) && type == XI_RawButtonRelease))
                    return;
                engine.Process(new InputEvent(button, type == XI_RawButtonPress, TimestampMs: Environment.TickCount64));
                break;
        }
    }

    public TimeSpan? GetIdleTime() => Status == InputBackendStatus.Running
        ? TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _lastInput))
        : null;

    public void Stop()
    {
        _stop = true;
        _thread?.Join(1000);
        _engine?.ReleaseAll();
        SetStatus(InputBackendStatus.Stopped, null);
    }

    public void Dispose() => Stop();

    private void SetStatus(InputBackendStatus status, string? message)
    {
        Status = status;
        StatusMessage = message;
        if (message is not null)
            Log.Info(Source, message);
        StatusChanged?.Invoke();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XIEventMask
    {
        public int deviceid;
        public int mask_len;
        public byte* mask;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XGenericEventCookie
    {
        public int type;
        public nuint serial;
        public int send_event;
        public nint display;
        public int extension;
        public int evtype;
        public uint cookie;
        public void* data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XIRawEvent
    {
        public int type;
        public nuint serial;
        public int send_event;
        public nint display;
        public int extension;
        public int evtype;
        public nuint time;
        public int deviceid;
        public int sourceid;
        public int detail;
        public int flags;
    }

    [LibraryImport(X11Lib)] private static partial int XInitThreads();
    [LibraryImport(X11Lib)] private static partial nint XOpenDisplay(nint name);
    [LibraryImport(X11Lib)] private static partial int XCloseDisplay(nint display);
    [LibraryImport(X11Lib)] private static partial nint XDefaultRootWindow(nint display);
    [LibraryImport(X11Lib)] private static partial int XFlush(nint display);
    [LibraryImport(X11Lib)] private static partial int XPending(nint display);
    [LibraryImport(X11Lib)] private static partial int XConnectionNumber(nint display);
    [LibraryImport(X11Lib)] private static partial int XNextEvent(nint display, void* ev);
    [LibraryImport(X11Lib)] private static partial int XGetEventData(nint display, XGenericEventCookie* cookie);
    [LibraryImport(X11Lib)] private static partial void XFreeEventData(nint display, XGenericEventCookie* cookie);
    [LibraryImport(X11Lib, StringMarshalling = StringMarshalling.Utf8)] private static partial int XQueryExtension(nint display, string name, int* opcode, int* firstEvent, int* firstError);
    [LibraryImport(XiLib)] private static partial int XISelectEvents(nint display, nint window, XIEventMask* masks, int count);
}
