namespace MicMute.Core.Config;

/// <summary>
/// Small runtime state persisted outside config.json (e.g. volumes saved by a soft mute, so a crash
/// never leaves a microphone at 0%).
/// </summary>
public sealed class AppState
{
    /// <summary>Device ID → volume (0-100) to restore after a volume-based soft mute.</summary>
    public Dictionary<string, int> SoftMutedVolumes { get; set; } = [];

    /// <summary>True once the v1 migration report has been shown.</summary>
    public bool MigrationReportShown { get; set; }

    /// <summary>True once the Linux hotkey-method chooser has been answered.</summary>
    public bool LinuxBackendChosen { get; set; }
}
