using MicMute.Platform.Linux.Audio;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio.Native;

[StructLayout(LayoutKind.Sequential)]
public unsafe struct PulseChannelMap
{
    public byte channels;
    public fixed int map[PulseNative.PA_CHANNELS_MAX];
}
