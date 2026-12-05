namespace MicMute.Core.Platform.Audio;

/// <summary>The OS mixer API for capture devices.</summary>
public interface IAudioBackend : IDisposable
{
    string Name { get; }

    IReadOnlyList<AudioDevice> GetCaptureDevices();

    AudioDevice? GetDefaultCaptureDevice();

    bool TryGetMute(string deviceId, out bool muted);

    bool TrySetMute(string deviceId, bool muted);

    bool TryGetVolume(string deviceId, out int volume);

    bool TrySetVolume(string deviceId, int volume);

    /// <summary>Mute or volume changed (by anyone). Raised on a backend thread.</summary>
    event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    /// <summary>Devices were added/removed or the default changed. Raised on a backend thread.</summary>
    event EventHandler? DevicesChanged;

    /// <summary>Starts metering a device; null if unsupported. May require permissions (macOS).</summary>
    ILevelMeter? CreateLevelMeter(string deviceId);

    /// <summary>Output (playback) devices, for the feedback-sound device picker.</summary>
    IReadOnlyList<AudioDevice> GetPlaybackDevices();
}