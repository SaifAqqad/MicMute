using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio.Native;

/// <summary>Leading fields of PulseSinkInfo.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct PulseSinkInfo
{
    public byte* name;
    public uint index;
    public byte* description;
}
