namespace MicMute.Platform.MacOS.Audio;

/// <summary>Where a device's mute or volume can be set.</summary>
/// <param name="Elements">The main element, or the channels when there's a control for each; empty without one.</param>
/// <param name="CoversAllChannels">False when some channels have no control, so they'd stay live.</param>
internal readonly record struct DeviceControl(uint[] Elements, bool CoversAllChannels)
{
    public bool Exists => Elements.Length > 0;
}