namespace MicMute.Core.Migration;

public sealed record MigrationNote(MigrationNoteKind Kind, string? Profile, string Message)
{
    public override string ToString() => Profile is null ? $"[{Kind}] {Message}" : $"[{Kind}] {Profile}: {Message}";
}
