using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>A position relative to a display (X/Y in the range 0..1 of the display's bounds).</summary>
public sealed class ScreenPosition
{
    /// <summary>The display it's on (see <see cref="Platform.Shell.DisplayIdentity"/>); null = the primary one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DisplayId { get; set; }

    public double X { get; set; }

    public double Y { get; set; }
}