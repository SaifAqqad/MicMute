using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Runtime;

namespace MicMute.Core.Microphones;

public sealed class ControllerOptions
{
    public int ReleaseDelayMs { get; init; } = 100;

    public bool ForceState { get; set; }

    public int? VolumeLock { get; init; }

    /// <summary>Auto mode: presses shorter than this toggle (v1 hybrid PTT: 200 ms).</summary>
    public int TapThresholdMs { get; init; } = 200;
}