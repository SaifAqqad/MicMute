namespace MicMute.Integrations.Tests.OpenRgb;

/// <summary>A device the fake OpenRGB server reports.</summary>
/// <param name="Type">OpenRGB's device_type (5 = keyboard, 6 = mouse).</param>
/// <param name="Zones">Zone names and LED counts.</param>
internal sealed record FakeDevice(string Name, int Type, params (string Name, int Leds)[] Zones);