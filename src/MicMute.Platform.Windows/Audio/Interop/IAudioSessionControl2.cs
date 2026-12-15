using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MicMute.Platform.Windows.Audio.Interop;

// WASAPI session interfaces. Method order must match the vtables.

/// <summary>IAudioSessionControl2, with IAudioSessionControl's methods first as in its vtable.</summary>
[GeneratedComInterface]
[Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
internal partial interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int state);

    [PreserveSig] int GetDisplayName(out nint name);

    [PreserveSig] int SetDisplayName(nint name, in Guid eventContext);

    [PreserveSig] int GetIconPath(out nint path);

    [PreserveSig] int SetIconPath(nint path, in Guid eventContext);

    [PreserveSig] int GetGroupingParam(out Guid grouping);

    [PreserveSig] int SetGroupingParam(in Guid grouping, in Guid eventContext);

    [PreserveSig] int RegisterAudioSessionNotification(nint client);

    [PreserveSig] int UnregisterAudioSessionNotification(nint client);

    [PreserveSig] int GetSessionIdentifier(out nint id);

    [PreserveSig] int GetSessionInstanceIdentifier(out nint id);

    [PreserveSig] int GetProcessId(out uint processId);

    [PreserveSig] int IsSystemSoundsSession();

    /// <summary>TRUE keeps Windows from turning other apps down when this session records from the communications device.</summary>
    [PreserveSig] int SetDuckingPreference(int optOut);
}