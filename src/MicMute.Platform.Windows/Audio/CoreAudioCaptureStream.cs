using MicMute.Core.Diagnostics;
using MicMute.Platform.Windows.Audio.Interop;
using System.Runtime.InteropServices.Marshalling;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;

namespace MicMute.Platform.Windows.Audio;

/// <summary>
/// A shared-mode capture stream that keeps a microphone recording while its level is watched, and
/// throws the audio away. Windows only updates an endpoint's peak meter while some app records from
/// it, so without one the level stays at 0 until a call, OBS or the Sound settings open the
/// microphone. It must not change anything for other apps: <see cref="CoreAudioPeakMeter"/> decides
/// when one may be open, and this opts out of the volume lowering Windows does for calls.
/// </summary>
internal sealed class CoreAudioCaptureStream : IDisposable
{
    private const string Source = "CoreAudio";

    /// <summary>200 ms, in 100 ns units: room for several 30 ms polls if one is late.</summary>
    private const long BufferDuration = 2_000_000;

    private readonly IAudioSessionControl2[] _sessions;
    private readonly IAudioClient _client;
    private readonly IAudioCaptureClient _capture;

    private CoreAudioCaptureStream(IAudioSessionControl2[] sessions, IAudioClient client, IAudioCaptureClient capture)
    {
        _sessions = sessions;
        _client = client;
        _capture = capture;
    }

    /// <summary>The stream stopped working (usually the device went away); open a new one later.</summary>
    public bool Failed { get; private set; }

    /// <summary>
    /// Starts recording from <paramref name="device"/>; null if Windows won't let us (privacy
    /// settings, another app using it exclusively) or if it can't be done without side effects.
    /// </summary>
    public static CoreAudioCaptureStream? TryOpen(IMMDevice device, IMMDevice? render)
    {
        // Windows counts any stream on the communications device as a call and turns every other app
        // down (by 80% by default). Opt out before the stream exists, on the microphone's session and
        // on the default playback device's, where Windows' own sample does it for a recording app.
        // Without the first, don't record at all.
        if (OptOutOfDucking(device) is not { } session)
        {
            return null;
        }

        IAudioSessionControl2[] sessions = render is not null && OptOutOfDucking(render) is { } renderSession ? [session, renderSession] : [session];

        // 8 kHz mono 16-bit, converted by the audio engine, is plenty to keep the endpoint running.
        // Drivers that refuse the conversion get the engine's own format instead.
        var client = Initialize(device, useMixFormat: false) ?? Initialize(device, useMixFormat: true);
        if (client is null)
        {
            ReleaseAll(sessions);
            return null;
        }

        int hr;
        if ((hr = client.GetService(IID_IAudioCaptureClient, out var pointer)) != 0)
        {
            Log.Debug(Source, $"Can't get the capture client: 0x{hr:X8}");
            Release(client);
            ReleaseAll(sessions);
            return null;
        }

        var capture = WrapUnique<IAudioCaptureClient>(pointer);
        if ((hr = client.Start()) != 0)
        {
            Log.Debug(Source, $"Can't start the capture stream: 0x{hr:X8}");
            Release(capture);
            Release(client);
            ReleaseAll(sessions);
            return null;
        }

        return new CoreAudioCaptureStream(sessions, client, capture);
    }

    private static IAudioSessionControl2? OptOutOfDucking(IMMDevice device)
    {
        int hr;
        if ((hr = device.Activate(IID_IAudioSessionManager, CLSCTX_ALL, 0, out var pointer)) != 0)
        {
            Log.Debug(Source, $"Can't get the session manager: 0x{hr:X8}");
            return null;
        }

        var manager = WrapUnique<IAudioSessionManager>(pointer);
        try
        {
            if ((hr = manager.GetAudioSessionControl(0, 0, out var control)) != 0)
            {
                Log.Debug(Source, $"Can't get the audio session: 0x{hr:X8}");
                return null;
            }

            var session = WrapUnique<IAudioSessionControl2>(control);
            if ((hr = session.SetDuckingPreference(1)) != 0)
            {
                Log.Debug(Source, $"Can't opt out of lowering other apps' volume: 0x{hr:X8}");
                Release(session);
                return null;
            }

            return session;
        }
        finally
        {
            Release(manager);
        }
    }

    private static unsafe IAudioClient? Initialize(IMMDevice device, bool useMixFormat)
    {
        int hr;
        if ((hr = device.Activate(IID_IAudioClient, CLSCTX_ALL, 0, out var pointer)) != 0)
        {
            Log.Debug(Source, $"Can't activate an audio client: 0x{hr:X8}");
            return null;
        }

        var client = WrapUnique<IAudioClient>(pointer);
        if (useMixFormat)
        {
            if ((hr = client.GetMixFormat(out var mixFormat)) == 0)
            {
                hr = client.Initialize(AUDCLNT_SHAREMODE_SHARED, 0, BufferDuration, 0, mixFormat, 0);
                CoTaskMemFree(mixFormat);
            }
        }
        else
        {
            var format = new WAVEFORMATEX
            {
                wFormatTag = WAVE_FORMAT_PCM,
                nChannels = 1,
                nSamplesPerSec = 8000,
                wBitsPerSample = 16,
                nBlockAlign = 2,
                nAvgBytesPerSec = 16000,
            };
            hr = client.Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
                BufferDuration, 0, (nint)(&format), 0);
        }

        if (hr != 0)
        {
            Log.Debug(Source, $"Can't open a capture stream ({(useMixFormat ? "mix" : "8 kHz")} format): 0x{hr:X8}");
            Release(client);
            return null;
        }

        return client;
    }

    /// <summary>Throws away what was recorded since the last call, so the buffer never fills.</summary>
    public void Drain()
    {
        if (Failed)
        {
            return;
        }

        int hr;
        while ((hr = _capture.GetNextPacketSize(out var frames)) == 0 && frames > 0)
        {
            if ((hr = _capture.GetBuffer(out _, out var read, out _, out _, out _)) != 0)
            {
                break;
            }

            _capture.ReleaseBuffer(read);
        }

        if (hr < 0)
        {
            Failed = true;
            Log.Debug(Source, $"Capture stream stopped: 0x{hr:X8}");
        }
    }

    public void Dispose()
    {
        _client.Stop();
        Release(_capture);
        Release(_client);
        ReleaseAll(_sessions);
    }

    private static void ReleaseAll(IAudioSessionControl2[] sessions)
    {
        foreach (var session in sessions)
        {
            Release(session);
        }
    }

    /// <summary>Releases now rather than at the next GC, so Windows stops showing the microphone as in use.</summary>
    private static void Release(object com)
    {
        if (com is ComObject wrapper)
        {
            wrapper.FinalRelease();
        }
    }
}