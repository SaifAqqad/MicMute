using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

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
