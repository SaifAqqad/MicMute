using MicMute.Core.Diagnostics;
using MicMute.Platform.Windows.Audio.Interop;
using System.Runtime.InteropServices.Marshalling;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;

namespace MicMute.Platform.Windows.Audio;

/// <summary>
/// A shared-mode playback stream in the audio engine's own format, so Windows doesn't convert what's
/// written to it. Use it from one thread.
/// </summary>
internal sealed unsafe class CoreAudioRenderStream : IDisposable
{
    private const string Source = "CoreAudio";

    /// <summary>30 ms, in 100 ns units: short enough to feel instant, long enough to not run dry on a busy PC.</summary>
    private const long BufferDuration = 300_000;

    private readonly IAudioClient _client;
    private readonly IAudioRenderClient _render;
    private readonly AutoResetEvent _needsData;
    private readonly int _channels;
    private readonly uint _bufferFrames;

    private CoreAudioRenderStream(IAudioClient client, IAudioRenderClient render, AutoResetEvent needsData, string deviceId, int channels, int sampleRate, uint bufferFrames)
    {
        _client = client;
        _render = render;
        _needsData = needsData;
        DeviceId = deviceId;
        _channels = channels;
        SampleRate = sampleRate;
        _bufferFrames = bufferFrames;
    }

    /// <summary>Fills a buffer of interleaved stereo, which arrives silent.</summary>
    public delegate void Mixer(Span<float> stereo);

    public string DeviceId { get; }

    public int SampleRate { get; }

    public bool IsRunning { get; private set; }

    /// <summary>Signaled while running, each time there's room for more audio.</summary>
    public WaitHandle NeedsData => _needsData;

    /// <summary>Opens a stopped stream; null if the device can't be used right now.</summary>
    public static CoreAudioRenderStream? TryOpen(IMMDevice device, string deviceId)
    {
        int hr;
        if ((hr = device.Activate(IID_IAudioClient, CLSCTX_ALL, 0, out var pointer)) != 0)
        {
            Log.Warn(Source, $"Can't open the playback device: 0x{hr:X8}");
            return null;
        }

        var client = WrapUnique<IAudioClient>(pointer);
        var needsData = new AutoResetEvent(false);
        if ((hr = client.GetMixFormat(out var format)) == 0)
        {
            var wave = *(WAVEFORMATEX*)format;
            var isFloat = wave.wBitsPerSample == 32
                && (wave.wFormatTag == WAVE_FORMAT_IEEE_FLOAT || (wave.wFormatTag == WAVE_FORMAT_EXTENSIBLE && *(ushort*)(format + SubFormatOffset) == WAVE_FORMAT_IEEE_FLOAT));
            hr = isFloat ? client.Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_EVENTCALLBACK, BufferDuration, 0, format, 0) : AUDCLNT_E_UNSUPPORTED_FORMAT;
            CoTaskMemFree(format);
            uint frames = 0;
            nint service = 0;
            if (hr == 0
                && (hr = client.SetEventHandle(needsData.SafeWaitHandle.DangerousGetHandle())) == 0
                && (hr = client.GetBufferSize(out frames)) == 0
                && (hr = client.GetService(IID_IAudioRenderClient, out service)) == 0)
            {
                return new CoreAudioRenderStream(client, WrapUnique<IAudioRenderClient>(service), needsData, deviceId, wave.nChannels, (int)wave.nSamplesPerSec, frames);
            }
        }

        Log.Warn(Source, $"Can't open a playback stream: 0x{hr:X8}");
        Release(client);
        needsData.Dispose();
        return null;
    }

    /// <summary>Starts playing what <paramref name="mix"/> provides; false if the device went away.</summary>
    public bool Start(Mixer mix)
    {
        if (!Fill(mix) || _client.Start() != 0)
        {
            return false;
        }

        IsRunning = true;
        return true;
    }

    /// <summary>Tops the buffer up; false if the device went away.</summary>
    public bool Fill(Mixer mix)
    {
        if (_client.GetCurrentPadding(out var queued) != 0)
        {
            return false;
        }

        var frames = _bufferFrames - queued;
        if (frames == 0)
        {
            return true;
        }

        if (_render.GetBuffer(frames, out var data) != 0)
        {
            return false;
        }

        var stereo = new float[frames * 2];
        mix(stereo);
        var output = new Span<float>((void*)data, (int)frames * _channels);
        output.Clear();
        for (var i = 0; i < (int)frames; i++)
        {
            if (_channels == 1)
            {
                output[i] = (stereo[i * 2] + stereo[(i * 2) + 1]) / 2;
            }
            else
            {
                // The front pair comes first in every surround layout.
                output[i * _channels] = stereo[i * 2];
                output[(i * _channels) + 1] = stereo[(i * 2) + 1];
            }
        }

        return _render.ReleaseBuffer(frames, 0) == 0;
    }

    /// <summary>Stops without closing: the device can power down and the PC go to sleep, and starting again is quick.</summary>
    public void Stop()
    {
        _client.Stop();
        _client.Reset();
        IsRunning = false;
    }

    public void Dispose()
    {
        _client.Stop();
        Release(_render);
        Release(_client);
        _needsData.Dispose();
    }

    private static void Release(object com)
    {
        if (com is ComObject wrapper)
        {
            wrapper.FinalRelease();
        }
    }
}