namespace MicMute.Integrations.OpenRgb;

/// <summary>A run of a controller's LEDs that OpenRGB names and colors on its own.</summary>
/// <param name="Name">Empty for the stand-in zone of a device whose zones couldn't be read.</param>
/// <param name="Start">Its first LED in the controller's LED list.</param>
internal sealed record OpenRgbZone(string Name, int Start, int LedCount);