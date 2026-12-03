using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Input.Native;

[StructLayout(LayoutKind.Sequential)]
public struct LinuxInputEvent
{
    public long tv_sec;
    public long tv_usec;
    public ushort type;
    public ushort code;
    public int value;
}
