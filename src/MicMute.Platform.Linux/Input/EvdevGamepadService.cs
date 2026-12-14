using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;
using System.Runtime.InteropServices;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

/// <summary>
/// Reads game controllers from /dev/input/event*. Desktops give the signed-in user access to
/// controllers themselves (logind's "uaccess"), so this works without MicMute's udev rule and next
/// to any hotkey method. Controllers are only read, never grabbed: games keep every button.
/// </summary>
public sealed unsafe class EvdevGamepadService : IGamepadService
{
    internal const string Source = "Gamepads";
    private const string InputDirectory = "/dev/input";
    private readonly Lock _lock = new();
    private readonly Dictionary<string, EvdevGamepad> _pads = [];
    private FileSystemWatcher? _watcher;
    private HotkeyEngine? _engine;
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
        if (_running || !Directory.Exists(InputDirectory))
        {
            return;
        }

        _engine = engine;
        _running = true;
        foreach (var path in Directory.EnumerateFiles(InputDirectory, "event*"))
        {
            TryOpen(path, notify: false);
        }

        _watcher = new FileSystemWatcher(InputDirectory, "event*") { EnableRaisingEvents = true };
        _watcher.Created += (_, e) => Task.Delay(300).ContinueWith(_ => TryOpen(e.FullPath, notify: true)); // let udev apply permissions
        _watcher.Deleted += (_, e) => Close(e.FullPath);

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
        _watcher?.Dispose();
        _watcher = null;
        List<EvdevGamepad> pads;
        lock (_lock)
        {
            pads = [.. _pads.Values];
            _pads.Clear();
        }

        foreach (var pad in pads)
        {
            pad.Dispose();
        }

        Log.Info(Source, "Stopped reading game controllers");
    }

    public void Dispose() => Stop();

    private void TryOpen(string path, bool notify)
    {
        if (!_running || _engine is not { } engine)
        {
            return;
        }

        lock (_lock)
        {
            if (_pads.ContainsKey(path))
            {
                return;
            }
        }

        var fd = open(path, O_RDONLY | O_NONBLOCK | O_CLOEXEC);
        if (fd < 0)
        {
            return;
        }

        if (Describe(fd) is not { } description)
        {
            close(fd);
            return;
        }

        var (name, vendor, product, triggers) = description;
        var info = new GamepadInfo(
            Interlocked.Increment(ref _nextId),
            GamepadMaps.FriendlyName(vendor, product, name),
            vendor != 0 ? GamepadMaps.HardwareId(vendor, product) : null,
            GamepadMaps.LayoutFor(vendor));
        var pad = new EvdevGamepad(this, path, fd, new GamepadState(info, engine), triggers);
        lock (_lock)
        {
            _pads[path] = pad;
        }

        Log.Info(Source, $"Connected: {info.Name} ({info.HardwareId ?? "no ID"}, {info.Layout}) at {path}");
        pad.Start();
        if (notify)
        {
            DevicesChanged?.Invoke();
        }
    }

    internal void Close(string path)
    {
        EvdevGamepad? pad;
        lock (_lock)
        {
            if (!_pads.Remove(path, out pad))
            {
                return;
            }
        }

        Log.Info(Source, $"Disconnected: {pad.State.Info.Name}");
        pad.Dispose();
        DevicesChanged?.Invoke();
    }

    /// <summary>
    /// Whether a device with these key bits is a game controller: it has joystick or gamepad buttons
    /// and no letter keys. Virtual keyboards (MicMute's own, remappers') declare every key code,
    /// controller buttons included, and are still keyboards.
    /// </summary>
    public static bool IsController(ReadOnlySpan<byte> keyBits) =>
        (TestBit(keyBits, BTN_GAMEPAD) || TestBit(keyBits, BTN_JOYSTICK)) && !(TestBit(keyBits, KEY_A) && TestBit(keyBits, KEY_SPACE));

    /// <summary>
    /// Name, IDs and analog trigger ranges of a controller, or null for anything else. Controllers
    /// have the joystick or gamepad buttons; their motion-sensor and touchpad devices don't.
    /// </summary>
    private static (string Name, int Vendor, int Product, AnalogTriggers Triggers)? Describe(int fd)
    {
        Span<byte> keyBits = stackalloc byte[(KEY_MAX / 8) + 1];
        fixed (byte* p = keyBits)
        {
            if (ioctl(fd, EVIOCGBIT(EV_KEY, keyBits.Length), p) < 0)
            {
                return null;
            }
        }

        if (!IsController(keyBits))
        {
            return null;
        }

        var gamepad = TestBit(keyBits, BTN_GAMEPAD);

        var id = stackalloc ushort[4]; // bustype, vendor, product, version
        var vendor = 0;
        var product = 0;
        if (ioctl(fd, EVIOCGID, id) >= 0)
        {
            vendor = id[1];
            product = id[2];
        }

        if (vendor == GamepadMaps.VendorValve && product == GamepadMaps.ProductSteamVirtual)
        {
            return null; // Steam Input's copy of a controller that's read directly
        }

        var nameBuffer = stackalloc byte[256];
        var name = ioctl(fd, EVIOCGNAME(256), nameBuffer) > 0 ? Marshal.PtrToStringUTF8((nint)nameBuffer) ?? string.Empty : string.Empty;

        // Analog triggers count only for real gamepads without digital trigger buttons: on plain
        // joysticks the same axes are throttles and rudders.
        var triggers = default(AnalogTriggers);
        if (gamepad && !TestBit(keyBits, 0x138))
        {
            triggers = new AnalogTriggers(Axis(fd, ABS_Z), Axis(fd, ABS_RZ), Axis(fd, ABS_BRAKE), Axis(fd, ABS_GAS));
        }

        return (name, vendor, product, triggers);
    }

    private static AxisRange? Axis(int fd, ushort code)
    {
        var info = stackalloc int[6]; // value, minimum, maximum, fuzz, flat, resolution
        return ioctl(fd, EVIOCGABS(code), info) >= 0 && info[2] > info[1] ? new AxisRange(info[1], info[2]) : null;
    }
}