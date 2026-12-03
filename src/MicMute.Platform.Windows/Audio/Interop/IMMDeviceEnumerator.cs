using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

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
