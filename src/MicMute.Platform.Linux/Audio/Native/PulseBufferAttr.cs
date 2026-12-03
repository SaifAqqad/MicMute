using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio.Native;

[StructLayout(LayoutKind.Sequential)]
public struct PulseBufferAttr
{
    public uint maxlength;
    public uint tlength;
    public uint prebuf;
    public uint minreq;
    public uint fragsize;
}
