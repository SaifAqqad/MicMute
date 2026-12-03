using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Audio;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

internal enum EDataFlow
{
    eRender = 0,
    eCapture = 1,
    eAll = 2,
}

internal enum ERole
{
    eConsole = 0,
    eMultimedia = 1,
    eCommunications = 2,
}

[StructLayout(LayoutKind.Sequential)]
internal struct PropertyKey
{
    public Guid fmtid;
    public uint pid;

    /// <summary>PKEY_Device_FriendlyName: "Headset Microphone (Razer Barracuda X)".</summary>
    public static PropertyKey FriendlyName => new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
}

[StructLayout(LayoutKind.Sequential)]
internal struct PropVariant
{
    public ushort vt;
    public ushort reserved1;
    public ushort reserved2;
    public ushort reserved3;
    public nint value;
    public nint value2;

    public const ushort VT_LPWSTR = 31;
}

[StructLayout(LayoutKind.Sequential)]
internal struct AudioVolumeNotificationData
{
    public Guid guidEventContext;
    public int bMuted;
    public float fMasterVolume;
    public uint nChannels;
    public float afChannelVolumes;
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
internal partial interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, uint stateMask, out IMMDeviceCollection devices);

    [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice device);

    [PreserveSig] int GetDevice(string id, out IMMDevice device);

    [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client);

    [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient client);
}

[GeneratedComInterface]
[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
internal partial interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out uint count);

    [PreserveSig] int Item(uint index, out IMMDevice device);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
internal partial interface IMMDevice
{
    [PreserveSig] int Activate(in Guid iid, uint clsCtx, nint activationParams, out nint result);

    [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore store);

    [PreserveSig] int GetId(out string id);

    [PreserveSig] int GetState(out uint state);
}

[GeneratedComInterface]
[Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
internal partial interface IPropertyStore
{
    [PreserveSig] int GetCount(out uint count);

    [PreserveSig] int GetAt(uint index, out PropertyKey key);

    [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
}

[GeneratedComInterface]
[Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
internal partial interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback notify);

    [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback notify);

    [PreserveSig] int GetChannelCount(out uint count);

    [PreserveSig] int SetMasterVolumeLevel(float levelDb, in Guid context);

    [PreserveSig] int SetMasterVolumeLevelScalar(float level, in Guid context);

    [PreserveSig] int GetMasterVolumeLevel(out float levelDb);

    [PreserveSig] int GetMasterVolumeLevelScalar(out float level);

    [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, in Guid context);

    [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, in Guid context);

    [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);

    [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);

    [PreserveSig] int SetMute(int mute, in Guid context);

    [PreserveSig] int GetMute(out int mute);
}

[GeneratedComInterface]
[Guid("657804FA-D6AD-4496-8A60-352752AF4F89")]
internal partial interface IAudioEndpointVolumeCallback
{
    [PreserveSig] int OnNotify(nint data);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0")]
internal partial interface IMMNotificationClient
{
    [PreserveSig] int OnDeviceStateChanged(string deviceId, uint newState);

    [PreserveSig] int OnDeviceAdded(string deviceId);

    [PreserveSig] int OnDeviceRemoved(string deviceId);

    [PreserveSig] int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? defaultDeviceId);

    [PreserveSig] int OnPropertyValueChanged(string deviceId, PropertyKey key);
}

[GeneratedComInterface]
[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
internal partial interface IAudioMeterInformation
{
    [PreserveSig] int GetPeakValue(out float peak);
}

[SupportedOSPlatform("windows")]
internal static partial class ComNative
{
    public static readonly Guid CLSID_MMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    public static readonly Guid IID_IMMDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    public static readonly Guid IID_IAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    public static readonly Guid IID_IAudioMeterInformation = new("C02216F6-8C67-4B5B-9D00-D008E73E0064");
    public const uint CLSCTX_ALL = 0x17;
    public const uint DEVICE_STATE_ACTIVE = 0x1;

    public static readonly StrategyBasedComWrappers Wrappers = new();

    [LibraryImport("ole32.dll")]
    public static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    [LibraryImport("ole32.dll")]
    public static partial int PropVariantClear(ref PropVariant value);

    public static T Wrap<T>(nint pointer)
    {
        try
        {
            return (T)Wrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.None);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }
}
