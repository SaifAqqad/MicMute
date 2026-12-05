using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Microphones;

/// <summary>A single device: a named one, or the system default (re-resolved on every use, as in v1).</summary>
public sealed class AudioDeviceTarget : IMicrophoneTarget
{
    private const string Source = "Microphone";
    private readonly IAudioBackend _backend;
    private readonly DeviceSelector _selector;
    private string? _deviceId;
    private string _name = "Microphone";

    public AudioDeviceTarget(IAudioBackend backend, DeviceSelector selector)
    {
        _backend = backend;
        _selector = selector;
        Resolve();
        _backend.DeviceChanged += OnDeviceChanged;
        _backend.DevicesChanged += OnDevicesChanged;
    }

    public string ShortName => new AudioDevice(string.Empty, _name, false).ShortName;

    public string FullName => _name;

    public bool IsMulti => false;

    public string? DeviceId => _deviceId;

    public event Action<bool, int?>? Changed;

    public event Action? DevicesChanged;

    private void Resolve()
    {
        var device = _selector.Kind == DeviceKind.Default
            ? _backend.GetDefaultCaptureDevice()
            : DeviceMatcher.Find(_backend.GetCaptureDevices(), _selector);
        _deviceId = device?.Id;
        _name = device?.Name ?? _selector.Name ?? "Microphone";
        if (device is null)
        {
            Log.Warn(Source, $"Microphone '{_selector.DisplayName}' not found");
        }
    }

    public bool? GetMuted()
    {
        if (_selector.Kind == DeviceKind.Default)
        {
            Resolve();
        }

        return _deviceId is not null && _backend.TryGetMute(_deviceId, out var muted) ? muted : null;
    }

    public bool SetMuted(bool muted)
    {
        if (_selector.Kind == DeviceKind.Default || _deviceId is null)
        {
            Resolve();
        }

        if (_deviceId is null)
        {
            return false;
        }

        if (_backend.TrySetMute(_deviceId, muted))
        {
            return true;
        }

        // The cached ID may be stale (device re-plugged); resolve and retry once (v1 behavior).
        Resolve();
        return _deviceId is not null && _backend.TrySetMute(_deviceId, muted);
    }

    public int? GetVolume() => _deviceId is not null && _backend.TryGetVolume(_deviceId, out var v) ? v : null;

    public void SetVolume(int volume)
    {
        if (_deviceId is not null)
        {
            _backend.TrySetVolume(_deviceId, volume);
        }
    }

    public void Reset() => Resolve();

    public ILevelMeter? CreateLevelMeter() => _deviceId is null ? null : _backend.CreateLevelMeter(_deviceId);

    private void OnDeviceChanged(object? sender, AudioDeviceChangedEventArgs e)
    {
        if (e.DeviceId == _deviceId)
        {
            Changed?.Invoke(e.Muted, e.Volume);
        }
    }

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        var previous = _deviceId;
        Resolve();
        if (previous != _deviceId)
        {
            Log.Info(Source, $"'{_selector.DisplayName}' now resolves to '{_name}'");
        }

        DevicesChanged?.Invoke();
    }

    public void Dispose()
    {
        _backend.DeviceChanged -= OnDeviceChanged;
        _backend.DevicesChanged -= OnDevicesChanged;
    }
}