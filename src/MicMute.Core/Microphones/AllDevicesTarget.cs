using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Audio;
using RentADeveloper.ResXLocalization;

namespace MicMute.Core.Microphones;

/// <summary>"All Microphones": every capture device, kept in sync as devices come and go.</summary>
public sealed class AllDevicesTarget : IMicrophoneTarget
{
    private readonly IAudioBackend _backend;
    private readonly IReadOnlyList<IMicrophoneTarget> _extra;
    private List<AudioDevice> _devices = [];
    private bool? _lastState;

    public AllDevicesTarget(IAudioBackend backend, IEnumerable<IMicrophoneTarget>? extraTargets = null)
    {
        _backend = backend;
        _extra = extraTargets?.ToList() ?? [];
        _devices = [.. _backend.GetCaptureDevices()];
        _backend.DeviceChanged += OnDeviceChanged;
        _backend.DevicesChanged += OnDevicesChanged;
        foreach (var extra in _extra)
        {
            extra.Changed += OnExtraChanged;
        }
    }

    public string ShortName => Localizer.Current.Get(StringsKeys.mic_allShort);

    public string FullName => string.Join(", ", _devices.Select(d => d.Name.Replace(",", string.Empty, StringComparison.Ordinal)).Concat(_extra.Select(e => e.FullName)));

    public bool IsMulti => true;

    public event Action<bool, int?>? Changed;

    public event Action? DevicesChanged;

    public bool? GetMuted()
    {
        // A refresh can adopt the system's state before MicMute has written anything.
        var muted = ReadMute();
        if (muted.HasValue)
        {
            _lastState = muted;
        }

        return muted;
    }

    private bool? ReadMute()
    {
        foreach (var device in _devices)
        {
            if (_backend.TryGetMute(device.Id, out var muted))
            {
                return muted;
            }
        }
        foreach (var extra in _extra)
        {
            if (extra.GetMuted() is { } muted)
            {
                return muted;
            }
        }
        return null;
    }

    public bool AnyDeviceIs(bool muted) =>
        _devices.Any(d => _backend.TryGetMute(d.Id, out var current) && current == muted)
        || _extra.Any(e => e.GetMuted() == muted);

    public bool SetMuted(bool muted)
    {
        _lastState = muted;
        var anySuccess = false;
        foreach (var device in _devices)
        {
            anySuccess |= _backend.TrySetMute(device.Id, muted);
        }

        foreach (var extra in _extra)
        {
            anySuccess |= extra.SetMuted(muted);
        }

        return anySuccess;
    }

    public int? GetVolume() => _devices.Count > 0 && _backend.TryGetVolume(_devices[0].Id, out var v) ? v : null;

    public void SetVolume(int volume)
    {
        foreach (var device in _devices)
        {
            _backend.TrySetVolume(device.Id, volume);
        }

        foreach (var extra in _extra)
        {
            extra.SetVolume(volume);
        }
    }

    public void Reset() => _devices = [.. _backend.GetCaptureDevices()];

    public ILevelMeter? CreateLevelMeter() => new CombinedLevelMeter(_devices.Select(d => _backend.CreateLevelMeter(d.Id)).OfType<ILevelMeter>().ToList());

    private void OnDeviceChanged(object? sender, AudioDeviceChangedEventArgs e)
    {
        if (_devices.Any(d => d.Id == e.DeviceId))
        {
            Changed?.Invoke(e.Muted, e.Volume);
        }
    }

    private void OnExtraChanged(bool muted, int? volume) => Changed?.Invoke(muted, volume);

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        var known = _devices.Select(d => d.Id).ToHashSet();
        _devices = [.. _backend.GetCaptureDevices()];
        // If no device has reported a state yet, adopt the first one's state on refresh.
        if (_lastState is { } muted)
        {
            foreach (var device in _devices.Where(d => !known.Contains(d.Id)))
            {
                _backend.TrySetMute(device.Id, muted);
            }
        }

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
}