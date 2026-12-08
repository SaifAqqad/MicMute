namespace MicMute.Integrations.Tests.OpenRgb;

/// <summary>An LED update the fake server received.</summary>
/// <param name="Zone">The zone index, or null for a whole-device update.</param>
/// <param name="Colors">One packed RGBColor per LED.</param>
internal sealed record LedWrite(string Device, int? Zone, uint[] Colors);