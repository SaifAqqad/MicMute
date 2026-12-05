namespace MicMute.Core.Platform.Audio;

public sealed class AudioDeviceChangedEventArgs(string deviceId, bool muted, int? volume) : EventArgs
{
    public string DeviceId { get; } = deviceId;

    public bool Muted { get; } = muted;

    /// <summary>Volume percentage (0-100) if known.</summary>
    public int? Volume { get; } = volume;
}