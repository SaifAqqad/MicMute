using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MicMute.Platform.Windows.Audio.Interop;

// WASAPI stream interfaces. Method order must match the vtables.

[GeneratedComInterface]
[Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317")]
internal partial interface IAudioCaptureClient
{
    [PreserveSig] int GetBuffer(out nint data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);

    [PreserveSig] int ReleaseBuffer(uint frames);

    [PreserveSig] int GetNextPacketSize(out uint frames);
}