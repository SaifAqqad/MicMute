namespace MicMute.Core.Platform;

/// <summary>A capture (input) device.</summary>
/// <param name="Id">Platform ID: Windows endpoint ID, macOS device UID, PulseAudio source name.</param>
/// <param name="Name">Friendly name, e.g. "Headset Microphone (Razer Barracuda X)".</param>
public sealed record AudioDevice(string Id, string Name, bool IsDefault, bool CanMute = true, bool CanSetVolume = true)
{
    /// <summary>The part before " (", as v1 shows on the OSD ("Headset Microphone").</summary>
    public string ShortName
    {
        get
        {
            var index = Name.IndexOf(" (", StringComparison.Ordinal);
            return index > 0 && Name.EndsWith(')') ? Name[..index] : Name;
        }
    }

    /// <summary>The part inside the parentheses ("Razer Barracuda X"), used for cross-OS name matching.</summary>
    public string? ProductName
    {
        get
        {
            var index = Name.IndexOf(" (", StringComparison.Ordinal);
            return index > 0 && Name.EndsWith(')') ? Name[(index + 2)..^1] : null;
        }
    }
}

public sealed class AudioDeviceChangedEventArgs(string deviceId, bool muted, int? volume) : EventArgs
{
    public string DeviceId { get; } = deviceId;

    public bool Muted { get; } = muted;

    /// <summary>Volume percentage (0-100) if known.</summary>
    public int? Volume { get; } = volume;
}

/// <summary>Peak level of a capture device (0-100), raised periodically while subscribed.</summary>
public interface ILevelMeter : IDisposable
{
    /// <summary>Raised on a background thread with the peak level (0-100).</summary>
    event Action<int>? LevelChanged;
}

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
