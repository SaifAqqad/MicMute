using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Tests.Fakes;

/// <summary>In-memory audio backend. Like real backends, it echoes our own changes as DeviceChanged events.</summary>
public sealed class FakeAudioBackend : IAudioBackend
{
    private readonly Dictionary<string, (AudioDevice Device, bool Muted, int Volume)> _devices = [];

    public string Name => "Fake";

    public string? DefaultId { get; set; }

    public int SetMuteCalls { get; private set; }

    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    public event EventHandler? DevicesChanged;

    public FakeAudioBackend Add(string id, string name, bool muted = false, int volume = 100, bool makeDefault = false)
    {
        _devices[id] = (new AudioDevice(id, name, false), muted, volume);
        if (makeDefault || DefaultId is null)
        {
            DefaultId = id;
        }

        return this;
    }

    public void Remove(string id)
    {
        _devices.Remove(id);
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Plug(string id, string name, bool muted = false)
    {
        Add(id, name, muted);
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool IsMuted(string id) => _devices[id].Muted;

    public int Volume(string id) => _devices[id].Volume;

    /// <summary>Simulates another app or the OS changing the device.</summary>
    public void External(string id, bool? muted = null, int? volume = null)
    {
        var d = _devices[id];
        _devices[id] = (d.Device, muted ?? d.Muted, volume ?? d.Volume);
        DeviceChanged?.Invoke(this, new AudioDeviceChangedEventArgs(id, _devices[id].Muted, _devices[id].Volume));
    }

    /// <summary>A change event that arrives late: it reports a state the device is no longer in.</summary>
    public void StaleEvent(string id, bool muted) =>
        DeviceChanged?.Invoke(this, new AudioDeviceChangedEventArgs(id, muted, _devices[id].Volume));

    /// <summary>How often the device list was read: microphones look theirs up again on every reset.</summary>
    public int ListCalls { get; private set; }

    public IReadOnlyList<AudioDevice> GetCaptureDevices()
    {
        ListCalls++;
        return _devices.Values.Select(d => d.Device with { IsDefault = d.Device.Id == DefaultId }).ToList();
    }

    public AudioDevice? GetDefaultCaptureDevice() => GetCaptureDevices().FirstOrDefault(d => d.IsDefault);

    public bool TryGetMute(string deviceId, out bool muted)
    {
        muted = _devices.TryGetValue(deviceId, out var d) && d.Muted;
        return _devices.ContainsKey(deviceId);
    }

    public bool TrySetMute(string deviceId, bool muted)
    {
        SetMuteCalls++;
        if (!_devices.ContainsKey(deviceId))
        {
            return false;
        }

        External(deviceId, muted: muted);
        return true;
    }

    public bool TryGetVolume(string deviceId, out int volume)
    {
        volume = _devices.TryGetValue(deviceId, out var d) ? d.Volume : 0;
        return _devices.ContainsKey(deviceId);
    }

    public bool TrySetVolume(string deviceId, int volume)
    {
        if (!_devices.ContainsKey(deviceId))
        {
            return false;
        }

        External(deviceId, volume: volume);
        return true;
    }

    /// <summary>Level meters handed out, by device; null until <see cref="Meters"/> is turned on with <see cref="WithMeters"/>.</summary>
    public Dictionary<string, FakeLevelMeter>? Meters { get; private set; }

    public FakeAudioBackend WithMeters()
    {
        Meters = [];
        return this;
    }

    public ILevelMeter? CreateLevelMeter(string deviceId)
    {
        if (Meters is null)
        {
            return null;
        }

        var meter = new FakeLevelMeter();
        Meters[deviceId] = meter;
        return meter;
    }

    public IReadOnlyList<AudioDevice> GetPlaybackDevices() => [];

    public void Dispose()
    {
    }
}