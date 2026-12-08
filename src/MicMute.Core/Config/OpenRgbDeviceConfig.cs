using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>A device an OpenRGB action colors, by name.</summary>
public sealed class OpenRgbDeviceConfig
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The zones to color; null colors the whole device, including zones it gains later.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Zones { get; set; }
}