using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

[GeneratedComInterface]
[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
internal partial interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out uint count);

    [PreserveSig] int Item(uint index, out IMMDevice device);
}