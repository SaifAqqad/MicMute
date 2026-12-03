using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;
using MicMute.Platform.Windows.Audio.Interop;

namespace MicMute.Platform.Windows.Audio;

internal sealed class CoreAudioEndpoint : IDisposable
{
    private readonly CoreAudioVolumeCallback _callback;

    public CoreAudioEndpoint(CoreAudioBackend owner, string id, IMMDevice device, IAudioEndpointVolume volume)
    {
        Device = device;
        Volume = volume;
        _callback = new CoreAudioVolumeCallback(owner, id);
        volume.RegisterControlChangeNotify(_callback);
    }

    public IMMDevice Device { get; }

    public IAudioEndpointVolume Volume { get; }

    public void Dispose() => Volume.UnregisterControlChangeNotify(_callback);
}
