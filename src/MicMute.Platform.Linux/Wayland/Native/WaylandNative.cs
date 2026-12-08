using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland.Native;

/// <summary>libwayland-client and the few libc calls a shared-memory Wayland client needs.</summary>
internal static unsafe partial class WaylandNative
{
    public const string Lib = "libwayland-client.so.0";

    /// <summary>WL_MARSHAL_FLAG_DESTROY: destroy the proxy once the request is sent (destructor requests).</summary>
    public const uint MarshalDestroy = 1;

    public const uint MfdCloexec = 1;
    public const int ProtRead = 1, ProtWrite = 2, MapShared = 1;
    public const int EfdCloexec = 0x80000, EfdNonblock = 0x800;

    [LibraryImport(Lib)] public static partial nint wl_display_connect(nint name);
    [LibraryImport(Lib)] public static partial void wl_display_disconnect(nint display);
    [LibraryImport(Lib)] public static partial int wl_display_get_fd(nint display);
    [LibraryImport(Lib)] public static partial int wl_display_roundtrip(nint display);
    [LibraryImport(Lib)] public static partial int wl_display_dispatch_pending(nint display);
    [LibraryImport(Lib)] public static partial int wl_display_prepare_read(nint display);
    [LibraryImport(Lib)] public static partial int wl_display_read_events(nint display);
    [LibraryImport(Lib)] public static partial void wl_display_cancel_read(nint display);
    [LibraryImport(Lib)] public static partial int wl_display_flush(nint display);
    [LibraryImport(Lib)] public static partial int wl_display_get_error(nint display);

    [LibraryImport(Lib)]
    public static partial nint wl_proxy_marshal_array_flags(nint proxy, uint opcode, nint iface, uint version, uint flags, WlArgument* args);

    [LibraryImport(Lib)]
    public static partial int wl_proxy_add_dispatcher(nint proxy, delegate* unmanaged<nint, nint, uint, nint, WlArgument*, int> dispatcher, nint implementation, nint data);

    [LibraryImport(Lib)] public static partial uint wl_proxy_get_version(nint proxy);
    [LibraryImport(Lib)] public static partial void wl_proxy_destroy(nint proxy);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int memfd_create(string name, uint flags);

    [LibraryImport("libc", SetLastError = true)] public static partial int ftruncate(int fd, long length);
    [LibraryImport("libc", SetLastError = true)] public static partial nint mmap(nint address, nuint length, int protection, int flags, int fd, long offset);
    [LibraryImport("libc", SetLastError = true)] public static partial int munmap(nint address, nuint length);
    [LibraryImport("libc", SetLastError = true)] public static partial int eventfd(uint initial, int flags);
}