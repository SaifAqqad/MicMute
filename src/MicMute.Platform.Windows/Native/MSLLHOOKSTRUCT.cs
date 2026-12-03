using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
public struct MSLLHOOKSTRUCT
{
    public int x;
    public int y;
    public uint mouseData;
    public uint flags;
    public uint time;
    public nint dwExtraInfo;
}
