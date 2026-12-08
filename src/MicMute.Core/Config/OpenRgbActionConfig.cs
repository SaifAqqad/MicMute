using MicMute.Core.Platform.Feedback;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>Sets OpenRGB devices to a color.</summary>
public sealed class OpenRgbActionConfig : ActionConfig
{
    public const string TypeName = "OpenRGB";

    protected override string TypeNameCore => TypeName;

    public string MuteColor { get; set; } = "#DC3545";

    public string UnmuteColor { get; set; } = "#007BFF";

    /// <summary>The devices to color; null colors every device, including ones connected later.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<OpenRgbDeviceConfig>? Devices { get; set; }

    /// <summary>Only devices whose name contains this text; empty = all devices. Ignored once <see cref="Devices"/> is set.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeviceFilter { get; set; }

    /// <summary>What this action asks of the lighting service for a microphone state.</summary>
    public LightingRequest ToRequest(bool muted) => new(
        muted ? MuteColor : UnmuteColor,
        Devices?.Select(d => new LightingTarget(d.Name, d.Zones)).ToList(),
        DeviceFilter);
}