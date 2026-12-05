using System.Runtime.InteropServices;

namespace MicMute.App.Feedback.Native;

/// <summary>Xlib's XSetWindowAttributes (64-bit layout); only the fields MicMute sets are declared.</summary>
[StructLayout(LayoutKind.Explicit, Size = 112)]
internal struct XSetWindowAttributes
{
    [FieldOffset(88)]
    public int override_redirect;
}