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

public sealed record MigrationNote(MigrationNoteKind Kind, string? Profile, string Message)
{
    public override string ToString() => Profile is null ? $"[{Kind}] {Message}" : $"[{Kind}] {Profile}: {Message}";
}

/// <summary>Summary of a one-time MicMute 1.x → 2 config migration, shown once in the UI.</summary>
public sealed class MigrationReport
{
    public string? FromVersion { get; set; }

    public string? SourcePath { get; set; }

    public List<MigrationNote> Notes { get; } = [];

    public bool HasWarnings => Notes.Any(n => n.Kind is MigrationNoteKind.Warning or MigrationNoteKind.Unsupported);

    internal void Add(MigrationNoteKind kind, string? profile, string message) => Notes.Add(new MigrationNote(kind, profile, message));

    public override string ToString() => string.Join(Environment.NewLine, Notes);
}
