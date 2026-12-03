using System.Text.Json.Serialization;

namespace MicMute.Core.Commands;

public sealed class MicrophoneStatus
{
    public int Index { get; set; }

    public string Name { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    /// <summary>"muted", "unmuted" or "unavailable".</summary>
    public string State { get; set; } = "unavailable";

    public string Mode { get; set; } = string.Empty;

    public string Device { get; set; } = string.Empty;
}
