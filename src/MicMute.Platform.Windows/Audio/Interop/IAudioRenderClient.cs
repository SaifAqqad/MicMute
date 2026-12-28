using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MicMute.Platform.Windows.Audio.Interop;

// WASAPI stream interfaces. Method order must match the vtables.

[GeneratedComInterface]
[Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2")]
internal partial interface IAudioRenderClient
{
    [PreserveSig] int GetBuffer(uint frames, out nint data);

    [PreserveSig] int ReleaseBuffer(uint frames, uint flags);
}