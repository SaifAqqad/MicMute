using System.Text.Json.Serialization;

namespace MicMute.Core.Commands;

public sealed class DeviceInfo
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool IsDefault { get; set; }

    public bool? Muted { get; set; }

    public int? Volume { get; set; }
}
