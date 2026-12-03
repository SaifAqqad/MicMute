using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
public struct MSG
{
    public nint hwnd;
    public uint message;
    public nint wParam;
    public nint lParam;
    public uint time;
    public int x;
    public int y;
}
