using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;
using MicMute.Platform.Windows.Audio.Interop;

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
