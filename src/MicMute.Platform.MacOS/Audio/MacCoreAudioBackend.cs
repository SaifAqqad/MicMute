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
    private const uint AudioDevicePropertyMute = 0x6D757465;        // 'mute'
    private const uint AudioDevicePropertyVolumeScalar = 0x766F6C6D; // 'volm'

    private static MacCoreAudioBackend? Current;
    private readonly Dictionary<string, int> _softMuted = [];
    private readonly HashSet<uint> _listening = [];
    private readonly Func<IDictionary<string, int>> _persistedSoftMutes;

    /// <param name="persistedSoftMutes">Saved volumes of soft-muted devices (from state.json), restored after a crash.</param>
    public MacCoreAudioBackend(Func<IDictionary<string, int>>? persistedSoftMutes = null)
    {
        Current = this;
        _persistedSoftMutes = persistedSoftMutes ?? (() => _softMuted);
        foreach (var (uid, volume) in _persistedSoftMutes())
        {
            _softMuted[uid] = volume;
        }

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
            if (!HasStreams(id, scope))
            {
                continue;
            }

            var uid = StringProperty(id, AudioDevicePropertyDeviceUID);
            if (uid is null)
            {
                continue;
            }

            if (scope == AudioDevicePropertyScopeInput)
            {
                Listen(id);
            }

            result.Add(new AudioDevice(uid, StringProperty(id, AudioObjectPropertyName) ?? uid, id == defaultInput,
                CanMute: Settable(id, AudioDevicePropertyMute) != null || Settable(id, AudioDevicePropertyVolumeScalar) != null,
                CanSetVolume: Settable(id, AudioDevicePropertyVolumeScalar) != null));
        }
        return result;
    }

    public AudioDevice? GetDefaultCaptureDevice()
    {
        var id = DefaultInput();
        var uid = id == 0 ? null : StringProperty(id, AudioDevicePropertyDeviceUID);
        return uid is null ? null : new AudioDevice(uid, StringProperty(id, AudioObjectPropertyName) ?? uid, true);
    }

    /// <summary>Element where the control is settable (main, then channel 1), or null.</summary>
    private static uint? Settable(uint device, uint selector)
    {
        foreach (var element in new uint[] { 0, 1 })
        {
            var address = Address(selector, AudioDevicePropertyScopeInput, element);
            if (AudioObjectHasProperty(device, &address) == 0)
            {
                continue;
            }

            byte settable;
            if (AudioObjectIsPropertySettable(device, &address, &settable) == 0 && settable != 0)
            {
                return element;
            }
        }
        return null;
    }

    public bool TryGetMute(string deviceId, out bool muted)
    {
        muted = false;
        if (FindByUid(deviceId) is not { } id)
        {
            return false;
        }

        if (_softMuted.ContainsKey(deviceId))
        {
            muted = true;
            return true;
        }
        if (Settable(id, AudioDevicePropertyMute) is { } element)
        {
            var address = Address(AudioDevicePropertyMute, AudioDevicePropertyScopeInput, element);
            uint value = 0;
            var size = 4u;
            if (AudioObjectGetPropertyData(id, &address, 0, null, &size, &value) == 0)
            {
                muted = value != 0;
                return true;
            }
        }
        muted = TryGetVolume(deviceId, out var volume) && volume == 0;
        return true;
    }

    public bool TrySetMute(string deviceId, bool muted)
    {
        if (FindByUid(deviceId) is not { } id)
        {
            return false;
        }

        if (Settable(id, AudioDevicePropertyMute) is { } element)
        {
            var address = Address(AudioDevicePropertyMute, AudioDevicePropertyScopeInput, element);
            var value = muted ? 1u : 0u;
            if (AudioObjectSetPropertyData(id, &address, 0, null, 4, &value) == 0)
            {
                return true;
            }
        }

        // Soft mute: volume 0 now, saved volume back on unmute.
        if (Settable(id, AudioDevicePropertyVolumeScalar) is null)
        {
            Log.Warn(Source, $"'{deviceId}' has no mute or volume control; macOS can't mute it");
            return false;
        }
        if (muted)
        {
            if (!_softMuted.ContainsKey(deviceId) && TryGetVolume(deviceId, out var current))
            {
                _softMuted[deviceId] = Math.Max(current, 1);
                _persistedSoftMutes()[deviceId] = _softMuted[deviceId];
            }
            return SetVolumeRaw(id, 0);
        }
        var restore = _softMuted.Remove(deviceId, out var saved) ? saved : 100;
        _persistedSoftMutes().Remove(deviceId);
        return SetVolumeRaw(id, restore);
    }

    public bool TryGetVolume(string deviceId, out int volume)
    {
        volume = 0;
        if (FindByUid(deviceId) is not { } id || Settable(id, AudioDevicePropertyVolumeScalar) is not { } element)
        {
            return false;
        }

        var address = Address(AudioDevicePropertyVolumeScalar, AudioDevicePropertyScopeInput, element);
        float value = 0;
        var size = 4u;
        if (AudioObjectGetPropertyData(id, &address, 0, null, &size, &value) != 0)
        {
            return false;
        }

        volume = (int)Math.Round(value * 100);
        return true;
    }

    public bool TrySetVolume(string deviceId, int volume)
    {
        if (_softMuted.ContainsKey(deviceId))
        {
            _softMuted[deviceId] = volume; // applied on unmute
            return true;
        }
        return FindByUid(deviceId) is { } id && SetVolumeRaw(id, volume);
    }

    private static bool SetVolumeRaw(uint id, int volume)
    {
        var ok = false;
        foreach (var element in new uint[] { 0, 1, 2 })
        {
            var address = Address(AudioDevicePropertyVolumeScalar, AudioDevicePropertyScopeInput, element);
            if (AudioObjectHasProperty(id, &address) == 0)
            {
                continue;
            }

            var value = Math.Clamp(volume, 0, 100) / 100f;
            ok |= AudioObjectSetPropertyData(id, &address, 0, null, 4, &value) == 0;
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
        foreach (var selector in new[] { AudioDevicePropertyMute, AudioDevicePropertyVolumeScalar })
        {
            foreach (var element in new uint[] { 0, 1 })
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