using System.Runtime.InteropServices;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using static MicMute.Platform.Linux.Audio.PulseNative;

namespace MicMute.Platform.Linux.Audio;

internal sealed class PulseSourceSnapshot
{
    public required string Name { get; init; }

    public required string Description { get; init; }

    public uint Index { get; init; }

    public bool Muted { get; init; }

    public int Volume { get; init; }

    public byte Channels { get; init; }

    public bool IsMonitor { get; init; }
}
