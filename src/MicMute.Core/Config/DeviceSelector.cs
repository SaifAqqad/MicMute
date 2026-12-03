using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class DeviceSelector : IEquatable<DeviceSelector>
{
    public DeviceKind Kind { get; set; } = DeviceKind.Default;

    /// <summary>Device name (friendly name / description), or "Strip[0]" / "Bus[1]" for Voicemeeter.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    /// <summary>Platform device ID (endpoint ID / UID / PulseAudio source name), when known.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; set; }

    /// <summary>Voicemeeter strip property used as the mute switch (Mute, A1..A5, B1..B3).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Property { get; set; }

    public static DeviceSelector Default => new() { Kind = DeviceKind.Default };

    public static DeviceSelector All => new() { Kind = DeviceKind.All };

    public static DeviceSelector Named(string name, string? id = null) => new() { Kind = DeviceKind.Named, Name = name, Id = id };

    public string DisplayName => Kind switch
    {
        DeviceKind.Default => "Default",
        DeviceKind.All => "All Microphones",
        DeviceKind.Voicemeeter => $"Voicemeeter {Name}",
        _ => Name ?? Id ?? "Unknown",
    };

    public bool Equals(DeviceSelector? other) =>
        other is not null && Kind == other.Kind
        && string.Equals(Name, other.Name, StringComparison.Ordinal)
        && string.Equals(Id, other.Id, StringComparison.Ordinal)
        && string.Equals(Property, other.Property, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as DeviceSelector);

    public override int GetHashCode() => HashCode.Combine(Kind, Name, Id, Property?.ToUpperInvariant());
}
