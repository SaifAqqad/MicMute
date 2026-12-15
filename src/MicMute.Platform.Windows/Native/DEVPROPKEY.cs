using System.Runtime.InteropServices;

namespace MicMute.Platform.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct DEVPROPKEY
{
    public Guid fmtid;
    public uint pid;
}