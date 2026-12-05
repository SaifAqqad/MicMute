using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Platform.Linux.Audio.Native;
using System.Runtime.InteropServices;
using static MicMute.Platform.Linux.Audio.PulseNative;

namespace MicMute.Platform.Linux.Audio;

/// <summary>Peak meter using a PA_STREAM_PEAK_DETECT record stream at 25 Hz (the pavucontrol technique).</summary>
internal sealed unsafe class PulseLevelMeter : ILevelMeter
{
    private readonly PulseAudioBackend _backend;
    private readonly GCHandle _self;
    private nint _stream;

    public PulseLevelMeter(PulseAudioBackend backend, string sourceName)
    {
        _backend = backend;
        _self = GCHandle.Alloc(this);
        pa_threaded_mainloop_lock(backend.Loop);
        try
        {
            var spec = new PulseSampleSpec { format = PA_SAMPLE_FLOAT32LE, rate = 25, channels = 1 };
            _stream = pa_stream_new(backend.Context, "MicMute activity indicator", &spec, 0);
            if (_stream == 0)
            {
                throw new InvalidOperationException("pa_stream_new failed");
            }

            pa_stream_set_read_callback(_stream, &OnRead, GCHandle.ToIntPtr(_self));
            var attr = new PulseBufferAttr { maxlength = uint.MaxValue, fragsize = sizeof(float), tlength = uint.MaxValue, prebuf = uint.MaxValue, minreq = uint.MaxValue };
            if (pa_stream_connect_record(_stream, sourceName, &attr, PA_STREAM_DONT_MOVE | PA_STREAM_PEAK_DETECT | PA_STREAM_ADJUST_LATENCY) < 0)
            {
                throw new InvalidOperationException("pa_stream_connect_record failed");
            }
        }
        finally
        {
            pa_threaded_mainloop_unlock(backend.Loop);
        }
    }

    public event Action<int>? LevelChanged;

    [UnmanagedCallersOnly]
    private static void OnRead(nint stream, nuint length, nint userdata)
    {
        var self = (PulseLevelMeter)GCHandle.FromIntPtr(userdata).Target!;
        void* data;
        nuint bytes;
        if (pa_stream_peek(stream, &data, &bytes) < 0)
        {
            return;
        }

        if (data is null)
        {
            if (bytes > 0)
            {
                pa_stream_drop(stream);
            }

            return;
        }
        var count = (int)(bytes / sizeof(float));
        var peak = 0f;
        var samples = (float*)data;
        for (var i = 0; i < count; i++)
        {
            peak = Math.Max(peak, Math.Abs(samples[i]));
        }

        pa_stream_drop(stream);
        self.LevelChanged?.Invoke(Math.Min((int)Math.Round(peak * 200), 100));
    }

    public void Dispose()
    {
        if (_stream == 0)
        {
            return;
        }

        pa_threaded_mainloop_lock(_backend.Loop);
        pa_stream_set_read_callback(_stream, null, 0);
        pa_stream_disconnect(_stream);
        pa_stream_unref(_stream);
        pa_threaded_mainloop_unlock(_backend.Loop);
        _stream = 0;
        _self.Free();
    }
}