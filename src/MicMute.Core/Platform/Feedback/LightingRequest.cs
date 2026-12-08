namespace MicMute.Core.Platform.Feedback;

/// <summary>
/// One color for a set of devices: what a lighting action wants right now. Devices are matched by
/// name, because OpenRGB renumbers them whenever one is plugged in or taken out.
/// </summary>
/// <param name="Color">"#RRGGBB".</param>
/// <param name="Devices">The devices to color; null colors every device, including ones connected later.</param>
/// <param name="DeviceFilter">With no device list: only devices whose name contains this text (hand-edited configs).</param>
public sealed record LightingRequest(string Color, IReadOnlyList<LightingTarget>? Devices = null, string? DeviceFilter = null)
{
    /// <summary>Whether this request colors a zone of a device. Devices without zones pass an empty zone name.</summary>
    public bool Covers(string device, string zone)
    {
        if (Devices is null)
        {
            return string.IsNullOrEmpty(DeviceFilter) || device.Contains(DeviceFilter, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var target in Devices)
        {
            if (string.Equals(target.Name, device, StringComparison.OrdinalIgnoreCase)
                && (target.Zones is not { Count: > 0 } zones || zones.Contains(zone, StringComparer.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }
}