using System.Text.Json.Serialization;

namespace MicMute.Core.Commands;

/// <summary>Machine-readable state (`micmute status --json`). Versioned so scripts can rely on it.</summary>
public sealed class StatusSnapshot
{
    public int Version { get; set; } = 1;

    public string Profile { get; set; } = string.Empty;

    public string DefaultProfile { get; set; } = string.Empty;

    public List<string> Profiles { get; set; } = [];

    /// <summary>"muted" when every microphone is muted, "unmuted" when any is live, "unavailable" otherwise.</summary>
    public string State { get; set; } = "unavailable";

    public bool HotkeysPaused { get; set; }

    public string? HotkeyBackend { get; set; }

    public List<MicrophoneStatus> Microphones { get; set; } = [];
}
