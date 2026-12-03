namespace MicMute.Core.Migration;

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
