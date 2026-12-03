using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using MicMute.Core.Runtime;

namespace MicMute.Core.Microphones;

public sealed class ControllerOptions
{
    public int PttDelayMs { get; init; } = 100;

    public bool ForceState { get; set; }

    public int? VolumeLock { get; init; }

    /// <summary>Hybrid PTT: presses shorter than this toggle (v1: 200 ms).</summary>
    public int HybridThresholdMs { get; init; } = 200;
}
