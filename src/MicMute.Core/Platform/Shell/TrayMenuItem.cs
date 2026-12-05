using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Shell;

public sealed class TrayMenuItem
{
    public required string Id { get; init; }

    public required string Text { get; init; }

    public bool Enabled { get; init; } = true;

    public bool? Checked { get; init; }

    /// <summary>Radio-style check (profiles).</summary>
    public bool Radio { get; init; }

    public bool IsSeparator { get; init; }

    public bool IsDefault { get; init; }

    /// <summary>macOS Option-key alternate / Windows Shift-click variant.</summary>
    public TrayMenuItem? Alternate { get; init; }

    public IReadOnlyList<TrayMenuItem>? Children { get; init; }

    public static TrayMenuItem Separator() => new() { Id = "-", Text = string.Empty, IsSeparator = true };
}