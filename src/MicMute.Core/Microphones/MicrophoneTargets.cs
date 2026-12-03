using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;

namespace MicMute.Core;

/// <summary>Something that can be muted: one device, the default device, all devices, a Voicemeeter strip.</summary>
public interface IMicrophoneTarget : IDisposable
{
    /// <summary>Short name for the OSD ("Headset Microphone", "Microphones").</summary>
    string ShortName { get; }

    /// <summary>Full name for actions ("Headset Microphone (Razer Barracuda X)" or a comma-separated list).</summary>
    string FullName { get; }

    bool IsMulti { get; }

    /// <summary>Current mute state, or null when the device is unavailable.</summary>
    bool? GetMuted();

    /// <returns>False when the device is unavailable (every device failed, for multi-targets).</returns>
    bool SetMuted(bool muted);

    int? GetVolume();

    void SetVolume(int volume);

    /// <summary>Re-resolves the device after it became unavailable (v1: disable + enable controller).</summary>
    void Reset();

    /// <summary>Mute or volume changed externally (any thread): muted, volume.</summary>
    event Action<bool, int?>? Changed;

    /// <summary>Devices were added/removed (any thread).</summary>
    event Action? DevicesChanged;

    ILevelMeter? CreateLevelMeter();
}

/// <summary>Creates targets for selectors the core doesn't handle itself (e.g. Voicemeeter).</summary>
public interface IMicrophoneTargetProvider
{
    bool CanCreate(DeviceSelector selector);

    IMicrophoneTarget Create(DeviceSelector selector);

    /// <summary>Selectable entries for the microphone picker.</summary>
    IEnumerable<(DeviceSelector Selector, string DisplayName)> ListTargets();

    /// <summary>Extra targets to include in "All Microphones" (v1 issue #105).</summary>
    IEnumerable<IMicrophoneTarget> CreateAllTargets() => [];
}

/// <summary>Resolves configured device names to backend devices (v1 matching rules + cross-OS fallback).</summary>
public static class DeviceMatcher
{
    public static AudioDevice? Find(IReadOnlyList<AudioDevice> devices, DeviceSelector selector)
    {
        if (!string.IsNullOrEmpty(selector.Id) && devices.FirstOrDefault(d => d.Id == selector.Id) is { } byId)
            return byId;

        var name = selector.Name;
        if (string.IsNullOrWhiteSpace(name))
            return null;

        return devices.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.Ordinal))
            ?? devices.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? devices.FirstOrDefault(d => d.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            ?? devices.FirstOrDefault(d => d.Id.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? FindByProduct(devices, name);
    }

    /// <summary>"Headset Microphone (Razer Barracuda X)" from Windows → a macOS/Linux device containing "Razer Barracuda X".</summary>
    private static AudioDevice? FindByProduct(IReadOnlyList<AudioDevice> devices, string name)
    {
        var product = new AudioDevice(string.Empty, name, false).ProductName;
        if (string.IsNullOrWhiteSpace(product) || product.Length < 4)
            return null;
        return devices.FirstOrDefault(d => d.Name.Contains(product, StringComparison.OrdinalIgnoreCase));
    }
}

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
            Log.Warn(Source, $"Microphone '{_selector.DisplayName}' not found");
    }

    public bool? GetMuted()
    {
        if (_selector.Kind == DeviceKind.Default)
            Resolve();
        return _deviceId is not null && _backend.TryGetMute(_deviceId, out var muted) ? muted : null;
    }

    public bool SetMuted(bool muted)
    {
        if (_selector.Kind == DeviceKind.Default || _deviceId is null)
            Resolve();
        if (_deviceId is null)
            return false;
        if (_backend.TrySetMute(_deviceId, muted))
            return true;

        // The cached ID may be stale (device re-plugged); resolve and retry once (v1 behavior).
        Resolve();
        return _deviceId is not null && _backend.TrySetMute(_deviceId, muted);
    }

    public int? GetVolume() => _deviceId is not null && _backend.TryGetVolume(_deviceId, out var v) ? v : null;

    public void SetVolume(int volume)
    {
        if (_deviceId is not null)
            _backend.TrySetVolume(_deviceId, volume);
    }

    public void Reset() => Resolve();

    public ILevelMeter? CreateLevelMeter() => _deviceId is null ? null : _backend.CreateLevelMeter(_deviceId);

    private void OnDeviceChanged(object? sender, AudioDeviceChangedEventArgs e)
    {
        if (e.DeviceId == _deviceId)
            Changed?.Invoke(e.Muted, e.Volume);
    }

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        var previous = _deviceId;
        Resolve();
        if (previous != _deviceId)
            Log.Info(Source, $"'{_selector.DisplayName}' now resolves to '{_name}'");
        DevicesChanged?.Invoke();
    }

    public void Dispose()
    {
        _backend.DeviceChanged -= OnDeviceChanged;
        _backend.DevicesChanged -= OnDevicesChanged;
    }
}

/// <summary>"All Microphones": every capture device, kept in sync as devices come and go.</summary>
public sealed class AllDevicesTarget : IMicrophoneTarget
{
    private readonly IAudioBackend _backend;
    private readonly IReadOnlyList<IMicrophoneTarget> _extra;
    private List<AudioDevice> _devices = [];
    private bool _lastState;

    public AllDevicesTarget(IAudioBackend backend, IEnumerable<IMicrophoneTarget>? extraTargets = null)
    {
        _backend = backend;
        _extra = extraTargets?.ToList() ?? [];
        _devices = [.. _backend.GetCaptureDevices()];
        _backend.DeviceChanged += OnDeviceChanged;
        _backend.DevicesChanged += OnDevicesChanged;
        foreach (var extra in _extra)
            extra.Changed += OnExtraChanged;
    }

    public string ShortName => "Microphones";

    public string FullName => string.Join(", ", _devices.Select(d => d.Name.Replace(",", string.Empty, StringComparison.Ordinal)).Concat(_extra.Select(e => e.FullName)));

    public bool IsMulti => true;

    public event Action<bool, int?>? Changed;

    public event Action? DevicesChanged;

    public bool? GetMuted()
    {
        foreach (var device in _devices)
        {
            if (_backend.TryGetMute(device.Id, out var muted))
                return muted;
        }
        foreach (var extra in _extra)
        {
            if (extra.GetMuted() is { } muted)
                return muted;
        }
        return null;
    }

    public bool SetMuted(bool muted)
    {
        _lastState = muted;
        var anySuccess = false;
        foreach (var device in _devices)
            anySuccess |= _backend.TrySetMute(device.Id, muted);
        foreach (var extra in _extra)
            anySuccess |= extra.SetMuted(muted);
        return anySuccess;
    }

    public int? GetVolume() => _devices.Count > 0 && _backend.TryGetVolume(_devices[0].Id, out var v) ? v : null;

    public void SetVolume(int volume)
    {
        foreach (var device in _devices)
            _backend.TrySetVolume(device.Id, volume);
        foreach (var extra in _extra)
            extra.SetVolume(volume);
    }

    public void Reset() => _devices = [.. _backend.GetCaptureDevices()];

    public ILevelMeter? CreateLevelMeter() => new CombinedLevelMeter(_devices.Select(d => _backend.CreateLevelMeter(d.Id)).OfType<ILevelMeter>().ToList());

    private void OnDeviceChanged(object? sender, AudioDeviceChangedEventArgs e)
    {
        if (_devices.Any(d => d.Id == e.DeviceId))
            Changed?.Invoke(e.Muted, e.Volume);
    }

    private void OnExtraChanged(bool muted, int? volume) => Changed?.Invoke(muted, volume);

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        var known = _devices.Select(d => d.Id).ToHashSet();
        _devices = [.. _backend.GetCaptureDevices()];
        // Reapply the current state to new devices (v1: UpdateMicArray).
        foreach (var device in _devices.Where(d => !known.Contains(d.Id)))
            _backend.TrySetMute(device.Id, _lastState);
        DevicesChanged?.Invoke();
    }

    public void Dispose()
    {
        _backend.DeviceChanged -= OnDeviceChanged;
        _backend.DevicesChanged -= OnDevicesChanged;
        foreach (var extra in _extra)
        {
            extra.Changed -= OnExtraChanged;
            extra.Dispose();
        }
    }

    private sealed class CombinedLevelMeter : ILevelMeter
    {
        private readonly List<ILevelMeter> _meters;
        private readonly int[] _levels;

        public CombinedLevelMeter(List<ILevelMeter> meters)
        {
            _meters = meters;
            _levels = new int[meters.Count];
            for (var i = 0; i < meters.Count; i++)
            {
                var index = i;
                meters[i].LevelChanged += level =>
                {
                    _levels[index] = level;
                    LevelChanged?.Invoke(_levels.Max());
                };
            }
        }

        public event Action<int>? LevelChanged;

        public void Dispose()
        {
            foreach (var meter in _meters)
                meter.Dispose();
        }
    }
}
