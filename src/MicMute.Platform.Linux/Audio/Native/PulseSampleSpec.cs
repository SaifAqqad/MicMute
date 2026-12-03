using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio.Native;

[StructLayout(LayoutKind.Sequential)]
public struct PulseSampleSpec
{
    public int format;
    public uint rate;
    public byte channels;
}
