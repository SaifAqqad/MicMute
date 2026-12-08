using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland.Native;

/// <summary><c>struct wl_interface</c>, what wayland-scanner would generate for a protocol object.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WlInterface
{
    public nint Name;
    public int Version;
    public int MethodCount;
    public nint Methods;
    public int EventCount;
    public nint Events;
}