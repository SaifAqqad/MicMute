using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
public struct MONITORINFO
{
    public uint cbSize;
    public RECT rcMonitor;
    public RECT rcWork;
    public uint dwFlags;
}
