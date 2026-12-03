using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>Sets OpenRGB devices to a color.</summary>
public sealed class OpenRgbActionConfig : ActionConfig
{
    public const string TypeName = "OpenRGB";

    protected override string TypeNameCore => TypeName;

    public string MuteColor { get; set; } = "#DC3545";

    public string UnmuteColor { get; set; } = "#007BFF";

    /// <summary>Only devices whose name contains this text; empty = all devices.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeviceFilter { get; set; }
}
