using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Platform.Windows.Audio.Interop;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;

namespace MicMute.Platform.Windows.Audio;

internal sealed class CoreAudioPeakMeter : ILevelMeter
{
    private readonly IAudioMeterInformation _meter;
    private readonly Timer _timer;

    public CoreAudioPeakMeter(IAudioMeterInformation meter)
    {
        _meter = meter;
        _timer = new Timer(_ => Poll(), null, 30, 30); // v1 polled at the device period (~10-30 ms)
    }

    public event Action<int>? LevelChanged;

    private void Poll()
    {
        try
        {
            if (_meter.GetPeakValue(out var peak) == 0)
            {
                LevelChanged?.Invoke(Math.Min((int)Math.Round(peak * 200), 100));
            }
        }
        catch (Exception ex)
        {
            Log.Debug("CoreAudio", $"Peak meter failed: {ex.Message}");
        }
    }

    public void Dispose() => _timer.Dispose();
}