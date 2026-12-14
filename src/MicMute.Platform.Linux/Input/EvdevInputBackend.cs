using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Input;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Input.Native;
using RentADeveloper.ResXLocalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

/// <summary>
/// "Direct input": reads keyboards and mice from /dev/input/event* (works on Wayland and X11).
/// Listen-only by default. When <see cref="EnableBlocking"/> is set and /dev/uinput is writable,
/// keyboards are grabbed (EVIOCGRAB) and every event the hotkey engine doesn't suppress is
/// re-emitted through a virtual uinput device, so non-passthrough hotkeys really block the key.
/// Mice are grabbed the same way, each through its own virtual mouse, but only while a blocking
/// hotkey uses a mouse button or the wheel: re-emitting every motion event isn't free.
/// Also tracks physical idle time for the AFK timeout.
/// </summary>
public sealed unsafe class EvdevInputBackend : IInputBackend, IIdleService
{
    internal const string Source = "Evdev";
    private const string InputDirectory = "/dev/input";
    private readonly Lock _lock = new();
    private readonly Dictionary<string, EvdevDevice> _devices = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private HotkeyEngine? _engine;
    private FileSystemWatcher? _watcher;
    private UinputDevice? _uinput;
    private Timer? _grabTimer;
    private bool _grabMice;
    private long _lastInputMs;
    private volatile bool _running;

    public string Name => Localizer.Current.Get(StringsKeys.input_evdev);

    /// <summary>Grab devices and re-inject unsuppressed events (needs /dev/uinput access).</summary>
    public bool EnableBlocking { get; set; } = true;

    public InputCapabilities Capabilities =>
        InputCapabilities.ModifierOnly | InputCapabilities.SidedModifiers | InputCapabilities.MouseButtons | InputCapabilities.KeyRelease
        | (_uinput is not null ? InputCapabilities.Suppression : InputCapabilities.None);

    public InputBackendStatus Status { get; private set; } = InputBackendStatus.Stopped;

    /// <summary>Kept as a function so it reads in the current language when the language changes.</summary>
    private Func<string>? _statusMessage;

    public string? StatusMessage => _statusMessage?.Invoke();

    public event Action? StatusChanged;

    /// <summary>True when at least one input device is readable by this user.</summary>
    public static bool HasAccess() =>
        Directory.Exists(InputDirectory) && Directory.EnumerateFiles(InputDirectory, "event*").Any(p => access(p, R_OK) == 0);

    public static bool HasUinputAccess() => access("/dev/uinput", W_OK) == 0;

    public void Start(HotkeyEngine engine)
    {
        _engine = engine;
        _running = true;

        if (!HasAccess())
        {
            SetStatus(InputBackendStatus.NeedsPermission, () => Localizer.Current.Get(StringsKeys.input_evdev_needsPermission));
            return;
        }

        if (EnableBlocking && HasUinputAccess())
        {
            try
            {
                _uinput = new UinputDevice();
            }
            catch (Exception ex)
            {
                Log.Warn(Source, $"uinput unavailable, hotkeys will pass through: {ex.Message}");
            }
        }

        foreach (var path in Directory.EnumerateFiles(InputDirectory, "event*"))
        {
            TryOpen(path);
        }

        _grabTimer = new Timer(_ => UpdateMouseGrabs());
        engine.RegistrationsChanged += ScheduleMouseGrabUpdate;
        UpdateMouseGrabs();

        _watcher = new FileSystemWatcher(InputDirectory, "event*") { EnableRaisingEvents = true };
        _watcher.Created += (_, e) => Task.Delay(300).ContinueWith(_ => TryOpen(e.FullPath)); // let udev apply permissions
        _watcher.Deleted += (_, e) => Close(e.FullPath);

        lock (_lock)
        {
            var count = _devices.Count;
            var blocking = _uinput is not null;
            SetStatus(count > 0 ? InputBackendStatus.Running : InputBackendStatus.NeedsPermission,
                count > 0 ? () => Localizer.Current.Get(blocking ? StringsKeys.input_evdev_readingBlocking : StringsKeys.input_evdev_reading, MessageArguments.FromValues(count)) : () => Localizer.Current.Get(StringsKeys.input_evdev_noDevices));
        }
    }

    public void Stop()
    {
        _running = false;
        _watcher?.Dispose();
        _watcher = null;
        if (_engine is not null)
        {
            _engine.RegistrationsChanged -= ScheduleMouseGrabUpdate;
        }

        _grabTimer?.Dispose();
        _grabTimer = null;
        _grabMice = false;
        List<EvdevDevice> devices;
        lock (_lock)
        {
            devices = [.. _devices.Values];
            _devices.Clear();
        }
        foreach (var device in devices)
        {
            device.Dispose();
        }

        _uinput?.Dispose();
        _uinput = null;
        _engine?.ReleaseAll();
        SetStatus(InputBackendStatus.Stopped, null);
    }

    public void Dispose() => Stop();

    public TimeSpan? GetIdleTime() => Status == InputBackendStatus.Running
        ? TimeSpan.FromMilliseconds(_clock.ElapsedMilliseconds - Interlocked.Read(ref _lastInputMs))
        : null;

    private void SetStatus(InputBackendStatus status, Func<string>? message)
    {
        Status = status;
        _statusMessage = message;
        if (message is not null)
        {
            Log.Info(Source, message());
        }

        StatusChanged?.Invoke();
    }

    private void TryOpen(string path)
    {
        if (!_running)
        {
            return;
        }

        lock (_lock)
        {
            if (_devices.ContainsKey(path))
            {
                return;
            }
        }

        var fd = open(path, O_RDONLY | O_NONBLOCK | O_CLOEXEC);
        if (fd < 0)
        {
            return;
        }

        var kind = Classify(fd, out var name);
        if (kind == EvdevDeviceKind.None || name.Contains("MicMute virtual", StringComparison.Ordinal))
        {
            close(fd);
            return;
        }

        // Keyboards are always grabbed; mice only while a blocking mouse hotkey needs it (UpdateMouseGrabs).
        var grab = _uinput is not null && kind.HasFlag(EvdevDeviceKind.Keyboard) && ioctl_int(fd, EVIOCGRAB, 1) == 0;
        var device = new EvdevDevice(this, path, fd, name, kind, grab ? _uinput : null);
        bool grabMouse;
        lock (_lock)
        {
            _devices[path] = device;
            grabMouse = _grabMice;
        }

        Log.Debug(Source, $"Opened {path} ({name}, {kind}{(grab ? ", grabbed" : string.Empty)})");
        if (grabMouse && IsGrabbableMouse(device))
        {
            device.GrabMouse();
        }

        device.Start();
    }

    /// <summary>Plain mice only. Keyboards with a pointer are already grabbed with the keyboard.</summary>
    private static bool IsGrabbableMouse(EvdevDevice device) =>
        device.Kind.HasFlag(EvdevDeviceKind.RelativeMouse) && !device.Kind.HasFlag(EvdevDeviceKind.Keyboard);

    /// <summary>Hotkeys are registered one by one when a profile loads; regrab once they settle.</summary>
    private void ScheduleMouseGrabUpdate() => _grabTimer?.Change(150, Timeout.Infinite);

    private void UpdateMouseGrabs()
    {
        var grab = _running && _uinput is not null && _engine is { } engine
            && engine.Definitions.Any(d => !d.Passthrough && d.Keys.Any(k => KeyInfo.IsMouseButton(k) || KeyInfo.IsWheel(k)));
        List<EvdevDevice> mice;
        lock (_lock)
        {
            if (grab == _grabMice)
            {
                return;
            }

            _grabMice = grab;
            mice = [.. _devices.Values.Where(IsGrabbableMouse)];
        }

        Log.Info(Source, grab ? $"Blocking mouse hotkeys: grabbing {mice.Count} mouse device(s)" : "No blocking mouse hotkeys: releasing mice");
        foreach (var mouse in mice)
        {
            if (grab)
            {
                mouse.GrabMouse();
            }
            else
            {
                mouse.ReleaseMouse();
            }
        }
    }

    private void Close(string path)
    {
        EvdevDevice? device;
        lock (_lock)
        {
            if (!_devices.Remove(path, out device))
            {
                return;
            }
        }
        device.Dispose();
    }

    private static EvdevDeviceKind Classify(int fd, out string name)
    {
        var nameBuffer = stackalloc byte[256];
        name = ioctl(fd, EVIOCGNAME(256), nameBuffer) > 0 ? Marshal.PtrToStringUTF8((nint)nameBuffer) ?? string.Empty : string.Empty;

        Span<byte> evBits = stackalloc byte[8];
        fixed (byte* p = evBits)
        {
            if (ioctl(fd, EVIOCGBIT(0, evBits.Length), p) < 0)
            {
                return EvdevDeviceKind.None;
            }
        }
        if (!TestBit(evBits, EV_KEY))
        {
            return EvdevDeviceKind.None;
        }

        Span<byte> keyBits = stackalloc byte[(KEY_MAX / 8) + 1];
        fixed (byte* p = keyBits)
        {
            if (ioctl(fd, EVIOCGBIT(EV_KEY, keyBits.Length), p) < 0)
            {
                return EvdevDeviceKind.None;
            }
        }

        // Game controllers are read on their own (EvdevGamepadService), and never grabbed.
        if (TestBit(keyBits, BTN_JOYSTICK) || TestBit(keyBits, BTN_GAMEPAD))
        {
            return EvdevDeviceKind.None;
        }

        var kind = EvdevDeviceKind.None;
        if (TestBit(keyBits, KEY_A) && TestBit(keyBits, KEY_SPACE))
        {
            kind |= EvdevDeviceKind.Keyboard;
        }
        else
        {
            for (var code = 1; code <= 0xff; code++)
            {
                if (TestBit(keyBits, code))
                {
                    kind |= EvdevDeviceKind.Keyboard; // media/macro keypads: still useful as hotkey sources
                    break;
                }
            }
        }
        if (TestBit(keyBits, BTN_LEFT) || TestBit(keyBits, BTN_SIDE))
        {
            kind |= EvdevDeviceKind.Mouse;

            // Touchpads and tablets report absolute axes; the virtual mouse can't re-emit those.
            Span<byte> relBits = stackalloc byte[(REL_MAX / 8) + 1];
            fixed (byte* p = relBits)
            {
                if (TestBit(evBits, EV_REL) && !TestBit(evBits, EV_ABS)
                    && ioctl(fd, EVIOCGBIT(EV_REL, relBits.Length), p) >= 0 && TestBit(relBits, REL_X) && TestBit(relBits, REL_Y))
                {
                    kind |= EvdevDeviceKind.RelativeMouse;
                }
            }
        }

        return kind;
    }

    internal void OnEvent(EvdevDevice device, in LinuxInputEvent ev)
    {
        var engine = _engine;
        if (engine is null)
        {
            return;
        }

        var output = device.Output;
        if (ev.type == EV_KEY)
        {
            Interlocked.Exchange(ref _lastInputMs, _clock.ElapsedMilliseconds);
            var key = KeyMaps.FromEvdev(ev.code);
            var result = key == Key.Unknown
                ? InputResult.Pass
                : engine.Process(new InputEvent(key, ev.value != 0, IsRepeat: ev.value == 2, TimestampMs: (ev.tv_sec * 1000) + (ev.tv_usec / 1000)));
            if (!result.Suppress)
            {
                output?.Forward(ev);
            }

            return;
        }

        if (ev.type == EV_REL)
        {
            Interlocked.Exchange(ref _lastInputMs, _clock.ElapsedMilliseconds);
            if (ev.code is REL_WHEEL or REL_HWHEEL && ev.value != 0)
            {
                var key = ev.code == REL_WHEEL ? (ev.value > 0 ? Key.WheelUp : Key.WheelDown) : (ev.value > 0 ? Key.WheelRight : Key.WheelLeft);
                var result = engine.Process(new InputEvent(key, true));
                if (!result.Suppress)
                {
                    output?.Forward(ev);
                }

                return;
            }
        }

        output?.Forward(ev);
    }
}