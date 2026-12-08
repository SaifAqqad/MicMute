using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland.Native;

/// <summary><c>struct wl_message</c>: a request or event's name, signature and argument interfaces.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WlMessage
{
    public nint Name;
    public nint Signature;
    public nint Types;
}