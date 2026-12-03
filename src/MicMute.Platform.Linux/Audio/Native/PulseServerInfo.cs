using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio.Native;

[StructLayout(LayoutKind.Sequential)]
public unsafe struct PulseServerInfo
{
    public byte* user_name;
    public byte* host_name;
    public byte* server_version;
    public byte* server_name;
    public PulseSampleSpec sample_spec;
    public byte* default_sink_name;
    public byte* default_source_name;
}
