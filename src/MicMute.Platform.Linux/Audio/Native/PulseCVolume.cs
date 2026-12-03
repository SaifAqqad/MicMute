using MicMute.Platform.Linux.Audio;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio.Native;

[StructLayout(LayoutKind.Sequential)]
public unsafe struct PulseCVolume
{
    public byte channels;
    public fixed uint values[PulseNative.PA_CHANNELS_MAX];
}
