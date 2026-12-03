using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Windows.Audio.Interop;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;

namespace MicMute.Platform.Windows.Audio;

[GeneratedComClass]
internal sealed partial class CoreAudioNotificationClient(CoreAudioBackend owner) : IMMNotificationClient
{
    private void Changed(string? id)
    {
        if (id is not null)
        {
            owner.Forget(id);
        }

        ThreadPool.QueueUserWorkItem(_ => owner.RaiseDevicesChanged());
    }

    public int OnDeviceStateChanged(string deviceId, uint newState)
    {
        Changed(deviceId);
        return 0;
    }

    public int OnDeviceAdded(string deviceId)
    {
        Changed(null);
        return 0;
    }

    public int OnDeviceRemoved(string deviceId)
    {
        Changed(deviceId);
        return 0;
    }

    public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? defaultDeviceId)
    {
        if (flow == EDataFlow.eCapture && role == ERole.eConsole)
        {
            Changed(null);
        }

        return 0;
    }

    public int OnPropertyValueChanged(string deviceId, PropertyKey key) => 0;
}