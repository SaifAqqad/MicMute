using MicMute.Core.Platform.Audio;
using MicMute.Platform.Windows.Audio.Interop;
using System.Runtime.InteropServices.Marshalling;

namespace MicMute.Platform.Windows.Audio;

[GeneratedComClass]
internal sealed partial class CoreAudioVolumeCallback(CoreAudioBackend owner, string id) : IAudioEndpointVolumeCallback
{
    public unsafe int OnNotify(nint data)
    {
        var notification = (AudioVolumeNotificationData*)data;
        var muted = notification->bMuted != 0;
        var volume = (int)Math.Round(notification->fMasterVolume * 100);
        ThreadPool.QueueUserWorkItem(_ => owner.RaiseDeviceChanged(new AudioDeviceChangedEventArgs(id, muted, volume)));
        return 0;
    }
}