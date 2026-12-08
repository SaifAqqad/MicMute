namespace MicMute.Core.Platform.Feedback;

/// <summary>A device a lighting service can color, for the settings device picker.</summary>
/// <param name="Name">Its name, which lighting actions store to pick it.</param>
/// <param name="Kind">What sort of device it is, for its icon.</param>
/// <param name="Zones">Its zone names in order; empty when the device has no separate zones.</param>
public sealed record LightingDevice(string Name, LightingDeviceKind Kind, IReadOnlyList<string> Zones);