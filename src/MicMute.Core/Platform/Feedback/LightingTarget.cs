namespace MicMute.Core.Platform.Feedback;

/// <summary>A device a lighting request colors.</summary>
/// <param name="Name">The device name as the lighting service reports it.</param>
/// <param name="Zones">The zones to color; null or empty colors the whole device.</param>
public sealed record LightingTarget(string Name, IReadOnlyList<string>? Zones = null);