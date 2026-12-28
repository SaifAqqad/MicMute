using MicMute.Core.Platform.Shell;

namespace MicMute.Platform.Windows;

/// <summary>A connected monitor.</summary>
/// <param name="DeviceName">The GDI name of the output showing it, like <c>\\.\DISPLAY1</c>.</param>
/// <param name="Identity">What it's recognized by.</param>
public sealed record DisplayInfo(string DeviceName, DisplayIdentity Identity);