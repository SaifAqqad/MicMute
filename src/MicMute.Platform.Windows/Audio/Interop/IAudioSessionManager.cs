using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MicMute.Platform.Windows.Audio.Interop;

// WASAPI session interfaces. Method order must match the vtables.

[GeneratedComInterface]
[Guid("BFA971F1-4D5E-40BB-935E-967039BFBEE4")]
internal partial interface IAudioSessionManager
{
    /// <summary>A null <paramref name="sessionGuid"/> is the process's default session, which streams join unless told otherwise.</summary>
    [PreserveSig] int GetAudioSessionControl(nint sessionGuid, uint streamFlags, out nint control);

    [PreserveSig] int GetSimpleAudioVolume(nint sessionGuid, uint streamFlags, out nint volume);
}