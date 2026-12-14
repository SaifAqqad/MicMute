namespace MicMute.Platform.Linux.Input;

/// <summary>Axes that carry analog triggers: Z/RZ (Xbox driver) or brake/gas (Bluetooth Xbox controllers).</summary>
internal readonly record struct AnalogTriggers(AxisRange? Z, AxisRange? Rz, AxisRange? Brake, AxisRange? Gas);