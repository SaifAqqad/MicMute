using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio.Native;

/// <summary>Leading fields of PulseSourceInfo (introspect.h); only these are read.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct PulseSourceInfo
{
    public byte* name;
    public uint index;
    public byte* description;
    public PulseSampleSpec sample_spec;
    public PulseChannelMap channel_map;
    public uint owner_module;
    public PulseCVolume volume;
    public int mute;
    public uint monitor_of_sink;
    public byte* monitor_of_sink_name;
}
