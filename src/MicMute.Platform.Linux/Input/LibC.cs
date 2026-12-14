using MicMute.Platform.Linux.Input.Native;
using System.Runtime.InteropServices;


namespace MicMute.Platform.Linux.Input;

internal static unsafe partial class LibC
{
    public const int O_RDONLY = 0x0000;
    public const int O_WRONLY = 0x0001;
    public const int O_NONBLOCK = 0x0800;
    public const int O_CLOEXEC = 0x80000;
    public const short POLLIN = 0x0001;
    public const int R_OK = 4;
    public const int W_OK = 2;

    // linux/input.h
    public const ushort EV_SYN = 0x00;
    public const ushort EV_KEY = 0x01;
    public const ushort EV_REL = 0x02;
    public const ushort EV_ABS = 0x03;
    public const ushort EV_MSC = 0x04;
    public const ushort SYN_REPORT = 0;
    public const ushort REL_X = 0x00;
    public const ushort REL_Y = 0x01;
    public const ushort REL_HWHEEL = 0x06;
    public const ushort REL_WHEEL = 0x08;
    public const ushort REL_WHEEL_HI_RES = 0x0b;
    public const ushort REL_HWHEEL_HI_RES = 0x0c;
    public const int KEY_MAX = 0x2ff;
    public const int REL_MAX = 0x0f;
    public const int KEY_A = 30;
    public const int KEY_SPACE = 57;
    public const int BTN_LEFT = 0x110;
    public const int BTN_SIDE = 0x113;
    public const int BTN_JOYSTICK = 0x120;
    public const int BTN_GAMEPAD = 0x130;
    public const int ABS_MAX = 0x3f;
    public const ushort ABS_Z = 0x02;
    public const ushort ABS_RZ = 0x05;
    public const ushort ABS_HAT0X = 0x10;
    public const ushort ABS_HAT0Y = 0x11;
    public const ushort ABS_GAS = 0x09;
    public const ushort ABS_BRAKE = 0x0a;

    public const ulong EVIOCGRAB = 0x40044590;
    public const ulong UI_SET_EVBIT = 0x40045564;
    public const ulong UI_SET_KEYBIT = 0x40045565;
    public const ulong UI_SET_RELBIT = 0x40045566;
    public const ulong UI_DEV_SETUP = 0x405c5503;
    public const ulong UI_DEV_CREATE = 0x5501;
    public const ulong UI_DEV_DESTROY = 0x5502;

    /// <summary>EVIOCGBIT(ev, len): read the event-type/code capability bitmask.</summary>
    public static ulong EVIOCGBIT(int ev, int len) => (2UL << 30) | ((ulong)(uint)len << 16) | ((ulong)'E' << 8) | (ulong)(uint)(0x20 + ev);

    /// <summary>EVIOCGID: bus type, vendor, product and version (struct input_id).</summary>
    public const ulong EVIOCGID = 0x80084502;

    /// <summary>EVIOCGABS(abs): an absolute axis's range (struct input_absinfo).</summary>
    public static ulong EVIOCGABS(int abs) => (2UL << 30) | (24UL << 16) | ((ulong)'E' << 8) | (ulong)(uint)(0x40 + abs);

    /// <summary>EVIOCGKEY(len): which keys are held now.</summary>
    public static ulong EVIOCGKEY(int len) => (2UL << 30) | ((ulong)(uint)len << 16) | ((ulong)'E' << 8) | 0x18;

    /// <summary>EVIOCGNAME(len): device name.</summary>
    public static ulong EVIOCGNAME(int len) => (2UL << 30) | ((ulong)(uint)len << 16) | ((ulong)'E' << 8) | 0x06;

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int open(string path, int flags);

    [LibraryImport("libc", SetLastError = true)]
    public static partial int close(int fd);

    [LibraryImport("libc", SetLastError = true)]
    public static partial nint read(int fd, void* buffer, nint count);

    [LibraryImport("libc", SetLastError = true)]
    public static partial nint write(int fd, void* buffer, nint count);

    [LibraryImport("libc", SetLastError = true)]
    public static partial int poll(PollFd* fds, nuint nfds, int timeout);

    [LibraryImport("libc", SetLastError = true)]
    public static partial int ioctl(int fd, ulong request, void* arg);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    public static partial int ioctl_int(int fd, ulong request, nint arg);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int access(string path, int mode);

    public static bool TestBit(ReadOnlySpan<byte> bits, int bit) => bit / 8 < bits.Length && (bits[bit / 8] & (1 << (bit % 8))) != 0;
}