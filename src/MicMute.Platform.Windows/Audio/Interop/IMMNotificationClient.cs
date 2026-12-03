using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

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
