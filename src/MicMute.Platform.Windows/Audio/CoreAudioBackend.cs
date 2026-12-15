using MicMute.Core.Platform.Audio;
using MicMute.Platform.Windows.Audio.Interop;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;

namespace MicMute.Platform.Windows.Audio;

/// <summary>Windows Core Audio: capture endpoints, mute/volume, change notifications and peak meters.</summary>
[SupportedOSPlatform("windows")]
public sealed partial class CoreAudioBackend : IAudioBackend
{
    private const string Source = "CoreAudio";
    private static readonly Guid EventContext = new("3B0B3F3A-6C2E-4C8E-9C61-4D6963724D75");

    private readonly IMMDeviceEnumerator _enumerator;
    private readonly CoreAudioNotificationClient _notifications;
    private readonly Dictionary<string, CoreAudioEndpoint> _endpoints = [];
    private readonly Lock _lock = new();

    public CoreAudioBackend()
    {
        Marshal.ThrowExceptionForHR(CoCreateInstance(CLSID_MMDeviceEnumerator, 0, CLSCTX_ALL, IID_IMMDeviceEnumerator, out var pointer));
        _enumerator = Wrap<IMMDeviceEnumerator>(pointer);
        _notifications = new CoreAudioNotificationClient(this);
        _enumerator.RegisterEndpointNotificationCallback(_notifications);
    }

    public string Name => "Windows Core Audio";

    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    public event EventHandler? DevicesChanged;

    public IReadOnlyList<AudioDevice> GetCaptureDevices() => List(EDataFlow.eCapture);

    public IReadOnlyList<AudioDevice> GetPlaybackDevices() => List(EDataFlow.eRender);

    private List<AudioDevice> List(EDataFlow flow)
    {
        var result = new List<AudioDevice>();
        var defaultId = DefaultId(flow);
        if (_enumerator.EnumAudioEndpoints(flow, DEVICE_STATE_ACTIVE, out var collection) != 0)
        {
            return result;
        }

        collection.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            if (collection.Item(i, out var device) != 0 || device.GetId(out var id) != 0)
            {
                continue;
            }

            result.Add(new AudioDevice(id, FriendlyName(device) ?? id, id == defaultId));
        }
        return result;
    }

    /// <summary>The default playback device, whose session Windows' own ducking sample opts out on.</summary>
    internal IMMDevice? DefaultRenderDevice() =>
        _enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eConsole, out var device) == 0 ? device : null;

    private string? DefaultId(EDataFlow flow) =>
        _enumerator.GetDefaultAudioEndpoint(flow, ERole.eConsole, out var device) == 0 && device.GetId(out var id) == 0 ? id : null;

    public AudioDevice? GetDefaultCaptureDevice()
    {
        if (_enumerator.GetDefaultAudioEndpoint(EDataFlow.eCapture, ERole.eConsole, out var device) != 0 || device.GetId(out var id) != 0)
        {
            return null;
        }

        return new AudioDevice(id, FriendlyName(device) ?? id, true);
    }

    private static string? FriendlyName(IMMDevice device) =>
        ReadProperty(device, PropertyKey.FriendlyName, value => value.vt == PropVariant.VT_LPWSTR ? Marshal.PtrToStringUni(value.value) : null);

    internal static Guid? ContainerId(IMMDevice device) =>
        ReadProperty(device, PropertyKey.ContainerId, value => value.vt == PropVariant.VT_CLSID ? ReadGuid(value.value) : (Guid?)null);

    private static unsafe Guid ReadGuid(nint pointer) => *(Guid*)pointer;

    private static T? ReadProperty<T>(IMMDevice device, PropertyKey key, Func<PropVariant, T?> read)
    {
        if (device.OpenPropertyStore(0 /* STGM_READ */, out var store) != 0)
        {
            return default;
        }

        if (store.GetValue(key, out var value) != 0)
        {
            return default;
        }

        try
        {
            return read(value);
        }
        finally
        {
            PropVariantClear(ref value);
        }
    }

    private CoreAudioEndpoint? GetEndpoint(string id)
    {
        lock (_lock)
        {
            if (_endpoints.TryGetValue(id, out var cached))
            {
                return cached;
            }
        }

        if (_enumerator.GetDevice(id, out var device) != 0)
        {
            return null;
        }

        if (device.Activate(IID_IAudioEndpointVolume, CLSCTX_ALL, 0, out var pointer) != 0)
        {
            return null;
        }

        var endpoint = new CoreAudioEndpoint(this, id, device, Wrap<IAudioEndpointVolume>(pointer));
        lock (_lock)
        {
            _endpoints[id] = endpoint;
        }

        return endpoint;
    }

    internal void Forget(string id)
    {
        lock (_lock)
        {
            if (_endpoints.Remove(id, out var endpoint))
            {
                endpoint.Dispose();
            }
        }
    }

    public bool TryGetMute(string deviceId, out bool muted)
    {
        muted = false;
        if (GetEndpoint(deviceId) is not { } endpoint || endpoint.Volume.GetMute(out var value) != 0)
        {
            return false;
        }

        muted = value != 0;
        return true;
    }

    public bool TrySetMute(string deviceId, bool muted)
    {
        var endpoint = GetEndpoint(deviceId);
        if (endpoint is null)
        {
            return false;
        }

        var hr = endpoint.Volume.SetMute(muted ? 1 : 0, EventContext);
        if (hr == 0 || hr == 1)
        {
            return true;
        }

        Forget(deviceId); // stale endpoint (device re-plugged): drop it so the next call re-activates
        return false;
    }

    public bool TryGetVolume(string deviceId, out int volume)
    {
        volume = 0;
        if (GetEndpoint(deviceId) is not { } endpoint || endpoint.Volume.GetMasterVolumeLevelScalar(out var level) != 0)
        {
            return false;
        }

        volume = (int)Math.Round(level * 100);
        return true;
    }

    public bool TrySetVolume(string deviceId, int volume) =>
        GetEndpoint(deviceId) is { } endpoint && endpoint.Volume.SetMasterVolumeLevelScalar(Math.Clamp(volume, 0, 100) / 100f, EventContext) is 0 or 1;

    internal void RaiseDeviceChanged(AudioDeviceChangedEventArgs args) => DeviceChanged?.Invoke(this, args);

    internal void RaiseDevicesChanged() => DevicesChanged?.Invoke(this, EventArgs.Empty);

    public ILevelMeter? CreateLevelMeter(string deviceId)
    {
        if (_enumerator.GetDevice(deviceId, out var device) != 0 || device.Activate(IID_IAudioMeterInformation, CLSCTX_ALL, 0, out var pointer) != 0)
        {
            return null;
        }

        return new CoreAudioPeakMeter(this, deviceId, device, Wrap<IAudioMeterInformation>(pointer));
    }

    public void Dispose()
    {
        _enumerator.UnregisterEndpointNotificationCallback(_notifications);
        lock (_lock)
        {
            foreach (var endpoint in _endpoints.Values)
            {
                endpoint.Dispose();
            }

            _endpoints.Clear();
        }
    }
}