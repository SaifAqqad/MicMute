using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

/// <summary>
/// "Direct input": reads keyboards and mice from /dev/input/event* (works on Wayland and X11).
/// Listen-only by default. When <see cref="EnableBlocking"/> is set and /dev/uinput is writable,
/// keyboards are grabbed (EVIOCGRAB) and every event the hotkey engine doesn't suppress is
/// re-emitted through a virtual uinput device, so non-passthrough hotkeys really block the key.
/// Also tracks physical idle time for the AFK timeout.
/// </summary>
public sealed unsafe class EvdevInputBackend : IInputBackend, IIdleService
{
    private const string Source = "Evdev";
    private const string InputDirectory = "/dev/input";
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Device> _devices = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private HotkeyEngine? _engine;
    private FileSystemWatcher? _watcher;
    private UinputDevice? _uinput;
    private long _lastInputMs;
    private volatile bool _running;

    public string Name => "Direct input";

    /// <summary>Grab devices and re-inject unsuppressed events (needs /dev/uinput access).</summary>
    public bool EnableBlocking { get; set; } = true;

    public InputCapabilities Capabilities =>
        InputCapabilities.ModifierOnly | InputCapabilities.SidedModifiers | InputCapabilities.MouseButtons | InputCapabilities.KeyRelease
        | (_uinput is not null ? InputCapabilities.Suppression : InputCapabilities.None);

    public InputBackendStatus Status { get; private set; } = InputBackendStatus.Stopped;

    public string? StatusMessage { get; private set; }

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
            SetStatus(InputBackendStatus.NeedsPermission, "MicMute can't read your keyboard yet. Grant Direct input access in Settings ▸ Permissions.");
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
            TryOpen(path);

        _watcher = new FileSystemWatcher(InputDirectory, "event*") { EnableRaisingEvents = true };
        _watcher.Created += (_, e) => Task.Delay(300).ContinueWith(_ => TryOpen(e.FullPath)); // let udev apply permissions
        _watcher.Deleted += (_, e) => Close(e.FullPath);

        lock (_lock)
        {
            var count = _devices.Count;
            SetStatus(count > 0 ? InputBackendStatus.Running : InputBackendStatus.NeedsPermission,
                count > 0 ? $"Reading {count} input device(s){(_uinput is not null ? " (blocking enabled)" : string.Empty)}" : "No readable keyboards or mice were found.");
        }
    }

    public void Stop()
    {
        _running = false;
        _watcher?.Dispose();
        _watcher = null;
        List<Device> devices;
        lock (_lock)
        {
            devices = [.. _devices.Values];
            _devices.Clear();
        }
        foreach (var device in devices)
            device.Dispose();
        _uinput?.Dispose();
        _uinput = null;
        _engine?.ReleaseAll();
        SetStatus(InputBackendStatus.Stopped, null);
    }

    public void Dispose() => Stop();

    public TimeSpan? GetIdleTime() => Status == InputBackendStatus.Running
        ? TimeSpan.FromMilliseconds(_clock.ElapsedMilliseconds - Interlocked.Read(ref _lastInputMs))
        : null;

    private void SetStatus(InputBackendStatus status, string? message)
    {
        Status = status;
        StatusMessage = message;
        if (message is not null)
            Log.Info(Source, message);
        StatusChanged?.Invoke();
    }

    private void TryOpen(string path)
    {
        if (!_running)
            return;
        lock (_lock)
        {
            if (_devices.ContainsKey(path))
                return;
        }

        var fd = open(path, O_RDONLY | O_NONBLOCK | O_CLOEXEC);
        if (fd < 0)
            return;

        var kind = Classify(fd, out var name);
        if (kind == DeviceKind.None || name.Contains("MicMute virtual", StringComparison.Ordinal))
        {
            close(fd);
            return;
        }

        // Only keyboards are grabbed: grabbing mice would mean re-injecting every motion event.
        var grab = _uinput is not null && kind.HasFlag(DeviceKind.Keyboard) && ioctl_int(fd, EVIOCGRAB, 1) == 0;
        var device = new Device(this, path, fd, name, grab);
        lock (_lock)
            _devices[path] = device;
        Log.Debug(Source, $"Opened {path} ({name}, {kind}{(grab ? ", grabbed" : string.Empty)})");
        device.Start();
    }

    private void Close(string path)
    {
        Device? device;
        lock (_lock)
        {
            if (!_devices.Remove(path, out device))
                return;
        }
        device.Dispose();
    }

    [Flags]
    private enum DeviceKind
    {
        None = 0,
        Keyboard = 1,
        Mouse = 2,
    }

    private static DeviceKind Classify(int fd, out string name)
    {
        var nameBuffer = stackalloc byte[256];
        name = ioctl(fd, EVIOCGNAME(256), nameBuffer) > 0 ? Marshal.PtrToStringUTF8((nint)nameBuffer) ?? string.Empty : string.Empty;

        Span<byte> evBits = stackalloc byte[8];
        fixed (byte* p = evBits)
        {
            if (ioctl(fd, EVIOCGBIT(0, evBits.Length), p) < 0)
                return DeviceKind.None;
        }
        if (!TestBit(evBits, EV_KEY))
            return DeviceKind.None;

        Span<byte> keyBits = stackalloc byte[(KEY_MAX / 8) + 1];
        fixed (byte* p = keyBits)
        {
            if (ioctl(fd, EVIOCGBIT(EV_KEY, keyBits.Length), p) < 0)
                return DeviceKind.None;
        }

        var kind = DeviceKind.None;
        if (TestBit(keyBits, KEY_A) && TestBit(keyBits, KEY_SPACE))
            kind |= DeviceKind.Keyboard;
        else
        {
            for (var code = 1; code <= 0xff; code++)
            {
                if (TestBit(keyBits, code))
                {
                    kind |= DeviceKind.Keyboard; // media/macro keypads: still useful as hotkey sources
                    break;
                }
            }
        }
        if (TestBit(keyBits, BTN_LEFT) || TestBit(keyBits, BTN_SIDE))
            kind |= DeviceKind.Mouse;
        return kind;
    }

    private void OnEvent(Device device, in input_event ev)
    {
        var engine = _engine;
        if (engine is null)
            return;

        if (ev.type == EV_KEY)
        {
            Interlocked.Exchange(ref _lastInputMs, _clock.ElapsedMilliseconds);
            var key = KeyMaps.FromEvdev(ev.code);
            var result = key == Key.Unknown
                ? InputResult.Pass
                : engine.Process(new InputEvent(key, ev.value != 0, IsRepeat: ev.value == 2, TimestampMs: (ev.tv_sec * 1000) + (ev.tv_usec / 1000)));
            if (device.Grabbed && !result.Suppress)
                _uinput?.Forward(ev);
            return;
        }

        if (ev.type == EV_REL)
        {
            Interlocked.Exchange(ref _lastInputMs, _clock.ElapsedMilliseconds);
            if (ev.code is REL_WHEEL or REL_HWHEEL && ev.value != 0)
            {
                var key = ev.code == REL_WHEEL ? (ev.value > 0 ? Key.WheelUp : Key.WheelDown) : (ev.value > 0 ? Key.WheelRight : Key.WheelLeft);
                var result = engine.Process(new InputEvent(key, true));
                if (device.Grabbed && !result.Suppress)
                    _uinput?.Forward(ev);
                return;
            }
        }

        if (device.Grabbed)
            _uinput?.Forward(ev);
    }

    private sealed class Device(EvdevInputBackend owner, string path, int fd, string name, bool grabbed) : IDisposable
    {
        private Thread? _thread;
        private volatile bool _stop;

        public bool Grabbed { get; } = grabbed;

        public string Path { get; } = path;

        public void Start()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = $"evdev {name}", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        private void Run()
        {
            const int batch = 64;
            var buffer = stackalloc input_event[batch];
            var pfd = new pollfd { fd = fd, events = POLLIN };
            while (!_stop)
            {
                var ready = poll(&pfd, 1, 250);
                if (ready <= 0 || _stop)
                    continue;
                var bytes = read(fd, buffer, sizeof(input_event) * batch);
                if (bytes <= 0)
                {
                    var errno = Marshal.GetLastPInvokeError();
                    if (errno is 11) // EAGAIN
                        continue;
                    break; // device gone
                }
                var count = (int)(bytes / sizeof(input_event));
                for (var i = 0; i < count; i++)
                {
                    try
                    {
                        owner.OnEvent(this, buffer[i]);
                    }
                    catch (Exception ex)
                    {
                        Log.Error(Source, "Input event handling failed", ex);
                        if (Grabbed)
                            owner._uinput?.Forward(buffer[i]); // never swallow keys because of a bug
                    }
                }
            }
        }

        public void Dispose()
        {
            _stop = true;
            _thread?.Join(500);
            if (Grabbed)
                ioctl_int(fd, EVIOCGRAB, 0);
            close(fd);
        }
    }

    /// <summary>Virtual keyboard/mouse used to re-emit events from grabbed devices.</summary>
    private sealed class UinputDevice : IDisposable
    {
        private readonly int _fd;
        private readonly Lock _writeLock = new();

        public UinputDevice()
        {
            _fd = open("/dev/uinput", O_WRONLY | O_NONBLOCK | O_CLOEXEC);
            if (_fd < 0)
                throw new IOException($"open(/dev/uinput) failed: errno {Marshal.GetLastPInvokeError()}");

            ioctl_int(_fd, UI_SET_EVBIT, EV_KEY);
            ioctl_int(_fd, UI_SET_EVBIT, EV_REL);
            ioctl_int(_fd, UI_SET_EVBIT, EV_SYN);
            ioctl_int(_fd, UI_SET_EVBIT, EV_MSC);
            for (var code = 1; code < 0x300; code++)
                ioctl_int(_fd, UI_SET_KEYBIT, code);
            foreach (var rel in new[] { REL_X, REL_Y, REL_WHEEL, REL_HWHEEL, REL_WHEEL_HI_RES, REL_HWHEEL_HI_RES })
                ioctl_int(_fd, UI_SET_RELBIT, rel);

            var setup = new uinput_setup { bustype = 0x06 /* BUS_VIRTUAL */, vendor = 0x4d4d, product = 0x0001, version = 1 };
            var name = Encoding.ASCII.GetBytes("MicMute virtual keyboard");
            for (var i = 0; i < name.Length; i++)
                setup.name[i] = name[i];
            if (ioctl(_fd, UI_DEV_SETUP, &setup) < 0 || ioctl_int(_fd, UI_DEV_CREATE, 0) < 0)
            {
                close(_fd);
                throw new IOException("uinput device creation failed");
            }
        }

        public void Forward(in input_event ev)
        {
            var copy = ev;
            copy.tv_sec = 0;
            copy.tv_usec = 0;
            lock (_writeLock)
                write(_fd, &copy, sizeof(input_event));
        }

        public void Dispose()
        {
            ioctl_int(_fd, UI_DEV_DESTROY, 0);
            close(_fd);
        }
    }
}

/// <summary>Grants "Direct input" access with a udev rule (uaccess: only the active local user).</summary>
public static class DirectInputPermissions
{
    public const string UdevRulePath = "/etc/udev/rules.d/70-micmute-input.rules";

    public static bool HasAccess() => EvdevInputBackend.HasAccess();


    public const string UdevRule = """
        # MicMute: let the active local user read keyboards and mice for global hotkeys ("Direct input"),
        # and create a virtual keyboard so blocking hotkeys can re-emit the keys they don't use.
        # Installed by MicMute (https://github.com/SaifAqqad/MicMute). Remove this file to revoke access.
        SUBSYSTEM=="input", KERNEL=="event*", ENV{ID_INPUT_KEYBOARD}=="1", TAG+="uaccess"
        SUBSYSTEM=="input", KERNEL=="event*", ENV{ID_INPUT_KEY}=="1", TAG+="uaccess"
        SUBSYSTEM=="input", KERNEL=="event*", ENV{ID_INPUT_MOUSE}=="1", TAG+="uaccess"
        KERNEL=="uinput", SUBSYSTEM=="misc", TAG+="uaccess", OPTIONS+="static_node=uinput"
        """;

    /// <summary>Installs the udev rule with pkexec (asks for the admin password via polkit).</summary>
    /// <returns>Error message, or null on success.</returns>
    public static async Task<string?> InstallUdevRuleAsync()
    {
        var temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"micmute-{Environment.ProcessId}.rules");
        await File.WriteAllTextAsync(temp, UdevRule + "\n").ConfigureAwait(false);
        try
        {
            var script = $"install -m 0644 '{temp}' '{UdevRulePath}' && udevadm control --reload-rules && udevadm trigger --subsystem-match=input --subsystem-match=misc --action=change";
            var info = new ProcessStartInfo("pkexec", ["/bin/sh", "-c", script]) { RedirectStandardError = true, UseShellExecute = false };
            using var process = Process.Start(info) ?? throw new InvalidOperationException("Can't start pkexec");
            var error = await process.StandardError.ReadToEndAsync().ConfigureAwait(false);
            await process.WaitForExitAsync().ConfigureAwait(false);
            if (process.ExitCode != 0)
                return process.ExitCode is 126 or 127 ? "Authorization was cancelled." : $"pkexec failed: {error.Trim()}";

            // udev applies the ACLs asynchronously.
            for (var i = 0; i < 20 && !EvdevInputBackend.HasAccess(); i++)
                await Task.Delay(100).ConfigureAwait(false);
            return EvdevInputBackend.HasAccess() ? null : "The rule was installed but access isn't active yet; log out and back in.";
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public static bool IsUdevRuleInstalled() => File.Exists(UdevRulePath) || File.Exists("/usr/lib/udev/rules.d/70-micmute-input.rules");
}
