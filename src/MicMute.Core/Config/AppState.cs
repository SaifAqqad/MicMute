namespace MicMute.Core.Config;

/// <summary>
/// Small runtime state persisted outside config.json (e.g. volumes saved by a soft mute, so a crash
/// never leaves a microphone at 0%).
/// </summary>
public sealed class AppState
{
    /// <summary>
    /// Device ID → the last volume above 0 (1-100) of a microphone muted by its volume, to restore
    /// when it's unmuted. Lock it to read or change it: the audio backend does both on its own threads.
    /// </summary>
    public Dictionary<string, int> SoftMutedVolumes { get; set; } = [];

    /// <summary>True once the v1 migration report has been shown.</summary>
    public bool MigrationReportShown { get; set; }

    /// <summary>True once the Linux hotkey-method chooser has been answered.</summary>
    public bool LinuxBackendChosen { get; set; }

    /// <summary>A copy that can be written to disk while this one keeps changing.</summary>
    public AppState Copy() => new()
    {
        SoftMutedVolumes = new Dictionary<string, int>(SoftMutedVolumes),
        MigrationReportShown = MigrationReportShown,
        LinuxBackendChosen = LinuxBackendChosen,
    };
}