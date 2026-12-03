using System.Runtime.InteropServices;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using static MicMute.Platform.Linux.Audio.PulseNative;

namespace MicMute.Platform.Linux.Audio;

internal sealed class PulseRequest(nint loop)
{
    public nint Loop { get; } = loop;

    public List<PulseSourceSnapshot> Sources { get; } = [];

    public List<(string Name, string Description)> Sinks { get; } = [];

    public string? DefaultSource { get; set; }

    public string? DefaultSink { get; set; }

    public bool Success { get; set; }
}
