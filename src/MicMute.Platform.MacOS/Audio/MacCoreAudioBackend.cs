using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Platform.MacOS.Native;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Audio;

/// <summary>
/// CoreAudio HAL backend. Many USB/Bluetooth/webcam microphones expose no mute control on macOS, so
/// this falls back to a "soft mute" (input volume 0, restoring the saved volume on unmute) and reports
/// devices with neither control as not mutable.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe partial class MacCoreAudioBackend : IAudioBackend
{
    private const string Source = "CoreAudio";
    private const string Lib = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";

    private const uint AudioObjectSystemObject = 1;
    private const uint AudioObjectPropertyScopeGlobal = 0x676C6F62; // 'glob'
    private const uint AudioDevicePropertyScopeInput = 0x696E7074;  // 'inpt'
    private const uint AudioDevicePropertyScopeOutput = 0x6F757470; // 'outp'
    private const uint AudioObjectPropertyElementMain = 0;
    private const uint AudioHardwarePropertyDevices = 0x64657623;  // 'dev#'
    private const uint AudioHardwarePropertyDefaultInputDevice = 0x64496E20; // 'dIn '
    private const uint AudioObjectPropertyName = 0x6C6E616D;       // 'lnam'
    private const uint AudioDevicePropertyDeviceUID = 0x75696420;   // 'uid '
    private const uint AudioDevicePropertyStreams = 0x73746D23;     // 'stm#'
    private const uint AudioDevicePropertyStreamConfiguration = 0x736C6179; // 'slay'
    private const uint AudioDevicePropertyMute = 0x6D757465;        // 'mute'
    private const uint AudioDevicePropertyVolumeScalar = 0x766F6C6D; // 'volm'

    private static MacCoreAudioBackend? Current;
    private readonly HashSet<uint> _listening = [];
    private readonly SoftMuteVolumes _softMutes;

    public MacCoreAudioBackend(SoftMuteVolumes softMutes)
    {
        Current = this;
        _softMutes = softMutes;
        var devices = Address(AudioHardwarePropertyDevices, AudioObjectPropertyScopeGlobal);
        AudioObjectAddPropertyListener(AudioObjectSystemObject, &devices, &OnHardwareChanged, 0);
        var defaultInput = Address(AudioHardwarePropertyDefaultInputDevice, AudioObjectPropertyScopeGlobal);
        AudioObjectAddPropertyListener(AudioObjectSystemObject, &defaultInput, &OnHardwareChanged, 0);
    }

    public string Name => "macOS CoreAudio";

    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    public event EventHandler? DevicesChanged;

    private static AudioPropertyAddress Address(uint selector, uint scope, uint element = AudioObjectPropertyElementMain) =>
        new() { Selector = selector, Scope = scope, Element = element };

    private static uint[] AllDeviceIds()
    {
        var address = Address(AudioHardwarePropertyDevices, AudioObjectPropertyScopeGlobal);
        uint size;
        if (AudioObjectGetPropertyDataSize(AudioObjectSystemObject, &address, 0, null, &size) != 0 || size == 0)
        {
            return [];
        }

        var ids = new uint[size / sizeof(uint)];
        fixed (uint* p = ids)
        {
            AudioObjectGetPropertyData(AudioObjectSystemObject, &address, 0, null, &size, p);
        }

        return ids;
    }

    private static bool HasStreams(uint device, uint scope)
    {
        var address = Address(AudioDevicePropertyStreams, scope);
        uint size;
        return AudioObjectGetPropertyDataSize(device, &address, 0, null, &size) == 0 && size > 0;
    }

    private static string? StringProperty(uint device, uint selector)
    {
        var address = Address(selector, AudioObjectPropertyScopeGlobal);
        nint value = 0;
        var size = (uint)sizeof(nint);
        if (AudioObjectGetPropertyData(device, &address, 0, null, &size, &value) != 0 || value == 0)
        {
            return null;
        }

        try
        {
            return ObjC.FromCFString(value);
        }
        finally
        {
            ObjC.CFRelease(value);
        }
    }

    private static uint DefaultInput()
    {
        var address = Address(AudioHardwarePropertyDefaultInputDevice, AudioObjectPropertyScopeGlobal);
        uint id = 0;
        var size = (uint)sizeof(uint);
        AudioObjectGetPropertyData(AudioObjectSystemObject, &address, 0, null, &size, &id);
        return id;
    }

    private static uint? FindByUid(string uid) =>
        AllDeviceIds().Cast<uint?>().FirstOrDefault(id => StringProperty(id!.Value, AudioDevicePropertyDeviceUID) == uid);

    public IReadOnlyList<AudioDevice> GetCaptureDevices() => List(AudioDevicePropertyScopeInput);

    public IReadOnlyList<AudioDevice> GetPlaybackDevices() => List(AudioDevicePropertyScopeOutput);

    private List<AudioDevice> List(uint scope)
    {
        var defaultInput = DefaultInput();
        var result = new List<AudioDevice>();
        foreach (var id in AllDeviceIds())
        {
            if (HasStreams(id, scope) && Describe(id, scope, id == defaultInput) is { } device)
            {
                result.Add(device);
            }
        }
        return result;
    }

    public AudioDevice? GetDefaultCaptureDevice()
    {
        var id = DefaultInput();
        return id == 0 ? null : Describe(id, AudioDevicePropertyScopeInput, isDefault: true);
    }

    private AudioDevice? Describe(uint id, uint scope, bool isDefault)
    {
        if (StringProperty(id, AudioDevicePropertyDeviceUID) is not { } uid)
        {
            return null;
        }

        var name = StringProperty(id, AudioObjectPropertyName) ?? uid;
        if (scope != AudioDevicePropertyScopeInput)
        {
            return new AudioDevice(uid, name, isDefault);
        }

        Listen(id);
        var hasVolume = Control(id, AudioDevicePropertyVolumeScalar).Exists;
        return new AudioDevice(uid, name, isDefault, CanMute: hasVolume || Control(id, AudioDevicePropertyMute).Exists, CanSetVolume: hasVolume);
    }

    private static uint InputChannels(uint device)
    {
        var address = Address(AudioDevicePropertyStreamConfiguration, AudioDevicePropertyScopeInput);
        uint size;
        if (AudioObjectGetPropertyDataSize(device, &address, 0, null, &size) != 0 || size < sizeof(uint))
        {
            return 0;
        }

        // AudioBufferList: a count, then { channels, byte size, data pointer } for each stream.
        var data = new byte[size];
        fixed (byte* p = data)
        {
            if (AudioObjectGetPropertyData(device, &address, 0, null, &size, p) != 0)
            {
                return 0;
            }

            uint channels = 0;
            var count = *(uint*)p;
            for (var i = 0; i < count && 8 + ((i + 1) * 16) <= size; i++)
            {
                channels += *(uint*)(p + 8 + (i * 16));
            }

            return channels;
        }
    }

    /// <summary>The device's control for all channels at once, or else the ones for each channel.</summary>
    private static DeviceControl Control(uint device, uint selector)
    {
        if (IsSettable(device, selector, AudioObjectPropertyElementMain))
        {
            return new DeviceControl([AudioObjectPropertyElementMain], true);
        }

        var channels = Math.Max(InputChannels(device), 1);
        var elements = new List<uint>();
        for (uint channel = 1; channel <= channels; channel++)
        {
            if (IsSettable(device, selector, channel))
            {
                elements.Add(channel);
            }
        }

        return new DeviceControl([.. elements], elements.Count == channels);
    }

    private static bool IsSettable(uint device, uint selector, uint element)
    {
        var address = Address(selector, AudioDevicePropertyScopeInput, element);
        byte settable;
        return AudioObjectHasProperty(device, &address) != 0
            && AudioObjectIsPropertySettable(device, &address, &settable) == 0 && settable != 0;
    }

    /// <summary>The mute control, unless it leaves channels live that turning the volume down would silence.</summary>
    private static DeviceControl MuteControl(uint device)
    {
        var mute = Control(device, AudioDevicePropertyMute);
        return mute.CoversAllChannels || !Control(device, AudioDevicePropertyVolumeScalar).CoversAllChannels ? mute : default;
    }

    public bool TryGetMute(string deviceId, out bool muted)
    {
        muted = false;
        if (FindByUid(deviceId) is not { } id)
        {
            return false;
        }

        if (MuteControl(id) is { Elements.Length: > 0 } control && ReadMute(id, control) is { } isMuted)
        {
            // With a mute control, volume 0 is the user's own setting unless MicMute fell back to it.
            muted = isMuted || (_softMutes.IsMuted(deviceId) && ReadVolume(id) == 0);
            return true;
        }

        muted = ReadVolume(id) == 0;
        return true;
    }

    public bool TrySetMute(string deviceId, bool muted)
    {
        if (FindByUid(deviceId) is not { } id)
        {
            return false;
        }

        if (MuteControl(id) is { Elements.Length: > 0 } control && WriteMute(id, control, muted)
            && (muted || !_softMutes.IsMuted(deviceId)))
        {
            return true;
        }

        // Soft mute: volume 0 now, saved volume back on unmute.
        if (!Control(id, AudioDevicePropertyVolumeScalar).Exists)
        {
            Log.Warn(Source, $"'{deviceId}' has no mute or volume control; macOS can't mute it");
            return false;
        }

        var current = ReadVolume(id);
        if (muted)
        {
            _softMutes.Mute(deviceId, current);
            return WriteVolume(id, 0);
        }

        return _softMutes.Unmute(deviceId, current) is not { } restore || WriteVolume(id, restore);
    }

    public bool TryGetVolume(string deviceId, out int volume)
    {
        var current = FindByUid(deviceId) is { } id ? ReadVolume(id) : null;
        volume = current ?? 0;
        return current is not null;
    }

    public bool TrySetVolume(string deviceId, int volume) =>
        FindByUid(deviceId) is { } id && (_softMutes.TryDefer(deviceId, volume, ReadVolume(id)) || WriteVolume(id, volume));

    /// <summary>Muted only if every channel is; null if it can't be read.</summary>
    private static bool? ReadMute(uint id, DeviceControl control)
    {
        foreach (var element in control.Elements)
        {
            var address = Address(AudioDevicePropertyMute, AudioDevicePropertyScopeInput, element);
            uint value = 0;
            var size = 4u;
            if (AudioObjectGetPropertyData(id, &address, 0, null, &size, &value) != 0)
            {
                return null;
            }

            if (value == 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool WriteMute(uint id, DeviceControl control, bool muted)
    {
        var ok = true;
        var value = muted ? 1u : 0u;
        foreach (var element in control.Elements)
        {
            var address = Address(AudioDevicePropertyMute, AudioDevicePropertyScopeInput, element);
            ok &= AudioObjectSetPropertyData(id, &address, 0, null, 4, &value) == 0;
        }

        return ok;
    }

    /// <summary>The loudest channel's volume (0-100), so a device only counts as silent when all of it is.</summary>
    private static int? ReadVolume(uint id)
    {
        int? volume = null;
        foreach (var element in Control(id, AudioDevicePropertyVolumeScalar).Elements)
        {
            var address = Address(AudioDevicePropertyVolumeScalar, AudioDevicePropertyScopeInput, element);
            float value = 0;
            var size = 4u;
            if (AudioObjectGetPropertyData(id, &address, 0, null, &size, &value) == 0)
            {
                // A volume just above 0 still lets sound through, so it doesn't round down to muted.
                volume = Math.Max(volume ?? 0, value > 0 ? Math.Max(1, (int)Math.Round(value * 100)) : 0);
            }
        }

        return volume;
    }

    private static bool WriteVolume(uint id, int volume)
    {
        var control = Control(id, AudioDevicePropertyVolumeScalar);
        var ok = control.Exists;
        var value = Math.Clamp(volume, 0, 100) / 100f;
        foreach (var element in control.Elements)
        {
            var address = Address(AudioDevicePropertyVolumeScalar, AudioDevicePropertyScopeInput, element);
            ok &= AudioObjectSetPropertyData(id, &address, 0, null, 4, &value) == 0;
        }

        return ok;
    }

    /// <summary>Peak metering needs an input capture stream (microphone permission + orange indicator); not enabled yet.</summary>
    public ILevelMeter? CreateLevelMeter(string deviceId) => null;

    private void Listen(uint id)
    {
        lock (_listening)
        {
            if (!_listening.Add(id))
            {
                return;
            }
        }

        var channels = InputChannels(id);
        foreach (var selector in new[] { AudioDevicePropertyMute, AudioDevicePropertyVolumeScalar })
        {
            for (uint element = 0; element <= channels; element++)
            {
                var address = Address(selector, AudioDevicePropertyScopeInput, element);
                if (AudioObjectHasProperty(id, &address) != 0)
                {
                    AudioObjectAddPropertyListener(id, &address, &OnDeviceProperty, (nint)id);
                }
            }
        }
    }

    [UnmanagedCallersOnly]
    private static int OnDeviceProperty(uint objectId, uint count, AudioPropertyAddress* addresses, nint clientData)
    {
        if (Current is not { } self)
        {
            return 0;
        }

        var uid = StringProperty(objectId, AudioDevicePropertyDeviceUID);
        if (uid is null)
        {
            return 0;
        }

        ThreadPool.QueueUserWorkItem(_ =>
        {
            self.TryGetMute(uid, out var muted);
            int? volume = self.TryGetVolume(uid, out var v) ? v : null;
            self.DeviceChanged?.Invoke(self, new AudioDeviceChangedEventArgs(uid, muted, volume));
        });
        return 0;
    }

    [UnmanagedCallersOnly]
    private static int OnHardwareChanged(uint objectId, uint count, AudioPropertyAddress* addresses, nint clientData)
    {
        if (Current is { } self)
        {
            ThreadPool.QueueUserWorkItem(_ => self.DevicesChanged?.Invoke(self, EventArgs.Empty));
        }

        return 0;
    }

    public void Dispose()
    {
    }

    [LibraryImport(Lib)] private static partial int AudioObjectGetPropertyDataSize(uint objectId, AudioPropertyAddress* address, uint qualifierSize, void* qualifier, uint* size);
    [LibraryImport(Lib)] private static partial int AudioObjectGetPropertyData(uint objectId, AudioPropertyAddress* address, uint qualifierSize, void* qualifier, uint* size, void* data);
    [LibraryImport(Lib)] private static partial int AudioObjectSetPropertyData(uint objectId, AudioPropertyAddress* address, uint qualifierSize, void* qualifier, uint size, void* data);
    [LibraryImport(Lib)] private static partial byte AudioObjectHasProperty(uint objectId, AudioPropertyAddress* address);
    [LibraryImport(Lib)] private static partial int AudioObjectIsPropertySettable(uint objectId, AudioPropertyAddress* address, byte* settable);
    [LibraryImport(Lib)] private static partial int AudioObjectAddPropertyListener(uint objectId, AudioPropertyAddress* address, delegate* unmanaged<uint, uint, AudioPropertyAddress*, nint, int> listener, nint clientData);
}