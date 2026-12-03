using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using static MicMute.Platform.Windows.Audio.ComNative;

namespace MicMute.Platform.Windows.Audio;

/// <summary>Windows Core Audio: capture endpoints, mute/volume, change notifications and peak meters.</summary>
[SupportedOSPlatform("windows")]
public sealed partial class CoreAudioBackend : IAudioBackend
{
    private const string Source = "CoreAudio";
    private static readonly Guid s_eventContext = new("3B0B3F3A-6C2E-4C8E-9C61-4D6963724D75");

    private readonly IMMDeviceEnumerator _enumerator;
    private readonly NotificationClient _notifications;
    private readonly Dictionary<string, Endpoint> _endpoints = [];
    private readonly Lock _lock = new();

    public CoreAudioBackend()
    {
        Marshal.ThrowExceptionForHR(CoCreateInstance(CLSID_MMDeviceEnumerator, 0, CLSCTX_ALL, IID_IMMDeviceEnumerator, out var pointer));
        _enumerator = Wrap<IMMDeviceEnumerator>(pointer);
        _notifications = new NotificationClient(this);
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
            return result;
        collection.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            if (collection.Item(i, out var device) != 0 || device.GetId(out var id) != 0)
                continue;
            result.Add(new AudioDevice(id, FriendlyName(device) ?? id, id == defaultId));
        }
        return result;
    }

    private string? DefaultId(EDataFlow flow) =>
        _enumerator.GetDefaultAudioEndpoint(flow, ERole.eConsole, out var device) == 0 && device.GetId(out var id) == 0 ? id : null;

    public AudioDevice? GetDefaultCaptureDevice()
    {
        if (_enumerator.GetDefaultAudioEndpoint(EDataFlow.eCapture, ERole.eConsole, out var device) != 0 || device.GetId(out var id) != 0)
            return null;
        return new AudioDevice(id, FriendlyName(device) ?? id, true);
    }

    private static string? FriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0 /* STGM_READ */, out var store) != 0)
            return null;
        if (store.GetValue(PropertyKey.FriendlyName, out var value) != 0)
            return null;
        try
        {
            return value.vt == PropVariant.VT_LPWSTR ? Marshal.PtrToStringUni(value.value) : null;
        }
        finally
        {
            PropVariantClear(ref value);
        }
    }

    private Endpoint? GetEndpoint(string id)
    {
        lock (_lock)
        {
            if (_endpoints.TryGetValue(id, out var cached))
                return cached;
        }

        if (_enumerator.GetDevice(id, out var device) != 0)
            return null;
        if (device.Activate(IID_IAudioEndpointVolume, CLSCTX_ALL, 0, out var pointer) != 0)
            return null;
        var endpoint = new Endpoint(this, id, device, Wrap<IAudioEndpointVolume>(pointer));
        lock (_lock)
            _endpoints[id] = endpoint;
        return endpoint;
    }

    private void Forget(string id)
    {
        lock (_lock)
        {
            if (_endpoints.Remove(id, out var endpoint))
                endpoint.Dispose();
        }
    }

    public bool TryGetMute(string deviceId, out bool muted)
    {
        muted = false;
        if (GetEndpoint(deviceId) is not { } endpoint || endpoint.Volume.GetMute(out var value) != 0)
            return false;
        muted = value != 0;
        return true;
    }

    public bool TrySetMute(string deviceId, bool muted)
    {
        var endpoint = GetEndpoint(deviceId);
        if (endpoint is null)
            return false;
        var hr = endpoint.Volume.SetMute(muted ? 1 : 0, s_eventContext);
        if (hr == 0 || hr == 1)
            return true;
        Forget(deviceId); // stale endpoint (device re-plugged): drop it so the next call re-activates
        return false;
    }

    public bool TryGetVolume(string deviceId, out int volume)
    {
        volume = 0;
        if (GetEndpoint(deviceId) is not { } endpoint || endpoint.Volume.GetMasterVolumeLevelScalar(out var level) != 0)
            return false;
        volume = (int)Math.Round(level * 100);
        return true;
    }

    public bool TrySetVolume(string deviceId, int volume) =>
        GetEndpoint(deviceId) is { } endpoint && endpoint.Volume.SetMasterVolumeLevelScalar(Math.Clamp(volume, 0, 100) / 100f, s_eventContext) is 0 or 1;

    public ILevelMeter? CreateLevelMeter(string deviceId)
    {
        if (_enumerator.GetDevice(deviceId, out var device) != 0 || device.Activate(IID_IAudioMeterInformation, CLSCTX_ALL, 0, out var pointer) != 0)
            return null;
        return new PeakMeter(Wrap<IAudioMeterInformation>(pointer));
    }

    public void Dispose()
    {
        _enumerator.UnregisterEndpointNotificationCallback(_notifications);
        lock (_lock)
        {
            foreach (var endpoint in _endpoints.Values)
                endpoint.Dispose();
            _endpoints.Clear();
        }
    }

    private sealed class Endpoint : IDisposable
    {
        private readonly VolumeCallback _callback;

        public Endpoint(CoreAudioBackend owner, string id, IMMDevice device, IAudioEndpointVolume volume)
        {
            Device = device;
            Volume = volume;
            _callback = new VolumeCallback(owner, id);
            volume.RegisterControlChangeNotify(_callback);
        }

        public IMMDevice Device { get; }

        public IAudioEndpointVolume Volume { get; }

        public void Dispose() => Volume.UnregisterControlChangeNotify(_callback);
    }

    [GeneratedComClass]
    private sealed partial class VolumeCallback(CoreAudioBackend owner, string id) : IAudioEndpointVolumeCallback
    {
        public unsafe int OnNotify(nint data)
        {
            var notification = (AudioVolumeNotificationData*)data;
            var muted = notification->bMuted != 0;
            var volume = (int)Math.Round(notification->fMasterVolume * 100);
            ThreadPool.QueueUserWorkItem(_ => owner.DeviceChanged?.Invoke(owner, new AudioDeviceChangedEventArgs(id, muted, volume)));
            return 0;
        }
    }

    [GeneratedComClass]
    private sealed partial class NotificationClient(CoreAudioBackend owner) : IMMNotificationClient
    {
        private void Changed(string? id)
        {
            if (id is not null)
                owner.Forget(id);
            ThreadPool.QueueUserWorkItem(_ => owner.DevicesChanged?.Invoke(owner, EventArgs.Empty));
        }

        public int OnDeviceStateChanged(string deviceId, uint newState)
        {
            Changed(deviceId);
            return 0;
        }

        public int OnDeviceAdded(string deviceId)
        {
            Changed(null);
            return 0;
        }

        public int OnDeviceRemoved(string deviceId)
        {
            Changed(deviceId);
            return 0;
        }

        public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? defaultDeviceId)
        {
            if (flow == EDataFlow.eCapture && role == ERole.eConsole)
                Changed(null);
            return 0;
        }

        public int OnPropertyValueChanged(string deviceId, PropertyKey key) => 0;
    }

    private sealed class PeakMeter : ILevelMeter
    {
        private readonly IAudioMeterInformation _meter;
        private readonly Timer _timer;

        public PeakMeter(IAudioMeterInformation meter)
        {
            _meter = meter;
            _timer = new Timer(_ => Poll(), null, 30, 30); // v1 polled at the device period (~10-30 ms)
        }

        public event Action<int>? LevelChanged;

        private void Poll()
        {
            try
            {
                if (_meter.GetPeakValue(out var peak) == 0)
                    LevelChanged?.Invoke(Math.Min((int)Math.Round(peak * 200), 100));
            }
            catch (Exception ex)
            {
                Log.Debug(Source, $"Peak meter failed: {ex.Message}");
            }
        }

        public void Dispose() => _timer.Dispose();
    }
}
