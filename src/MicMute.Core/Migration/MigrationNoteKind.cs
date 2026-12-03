namespace MicMute.Core.Migration;

public enum MigrationNoteKind
{
    /// <summary>Converted as-is; mentioned for transparency.</summary>
    Info,

    /// <summary>Converted with an adjustment (e.g. AFK minutes → milliseconds).</summary>
    Adjusted,

    /// <summary>Needs the user's attention (e.g. a hotkey that couldn't be parsed).</summary>
    Warning,

    /// <summary>Dropped because it isn't supported anymore or on this platform.</summary>
    Unsupported,
}
