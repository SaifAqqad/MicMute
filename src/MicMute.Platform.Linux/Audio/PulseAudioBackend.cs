using System.Runtime.InteropServices;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using static MicMute.Platform.Linux.Audio.PulseNative;

namespace MicMute.Platform.Linux.Audio;

/// <summary>
/// Capture-device control through libpulse (pipewire-pulse on modern distros, PulseAudio on older ones).
/// All calls take the threaded main-loop lock; events are raised on the thread pool.
/// </summary>
public sealed unsafe class PulseAudioBackend : IAudioBackend
{
    private const string Source = "Pulse";
    private readonly nint _loop;
    private readonly nint _context;
    private readonly GCHandle _self;
    private readonly Dictionary<string, byte> _channels = [];
    private readonly Dictionary<uint, string> _indexToName = [];
    private bool _disposed;

    public PulseAudioBackend()
    {
        _loop = pa_threaded_mainloop_new();
        if (_loop == 0)
            throw new InvalidOperationException("pa_threaded_mainloop_new failed");
        _self = GCHandle.Alloc(this);

        _context = pa_context_new(pa_threaded_mainloop_get_api(_loop), "MicMute");
        pa_context_set_state_callback(_context, &OnContextState, GCHandle.ToIntPtr(_self));
        if (pa_context_connect(_context, 0, 0, 0) < 0)
            throw new InvalidOperationException($"Can't connect to the sound server (error {pa_context_errno(_context)})");
        pa_threaded_mainloop_start(_loop);

        pa_threaded_mainloop_lock(_loop);
        try
        {
            while (true)
            {
                var state = pa_context_get_state(_context);
                if (state == PA_CONTEXT_READY)
                    break;
                if (state is PA_CONTEXT_FAILED or PA_CONTEXT_TERMINATED)
                    throw new InvalidOperationException("Can't connect to the sound server (PulseAudio/PipeWire)");
                pa_threaded_mainloop_wait(_loop);
            }

            pa_context_set_subscribe_callback(_context, &OnSubscription, GCHandle.ToIntPtr(_self));
            var op = pa_context_subscribe(_context, PA_SUBSCRIPTION_MASK_SOURCE | PA_SUBSCRIPTION_MASK_SINK | PA_SUBSCRIPTION_MASK_SERVER, null, 0);
            if (op != 0)
                pa_operation_unref(op);
        }
        finally
        {
            pa_threaded_mainloop_unlock(_loop);
        }
        Log.Info(Source, "Connected to the sound server");
    }

    public string Name => "PulseAudio/PipeWire";

    internal nint Loop => _loop;

    internal nint Context => _context;

    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    public event EventHandler? DevicesChanged;

    // ------------------------------------------------------------------ Queries

    private sealed class SourceSnapshot
    {
        public required string Name { get; init; }

        public required string Description { get; init; }

        public uint Index { get; init; }

        public bool Muted { get; init; }

        public int Volume { get; init; }

        public byte Channels { get; init; }

        public bool IsMonitor { get; init; }
    }

    private sealed class Request(nint loop)
    {
        public nint Loop { get; } = loop;

        public List<SourceSnapshot> Sources { get; } = [];

        public List<(string Name, string Description)> Sinks { get; } = [];

        public string? DefaultSource { get; set; }

        public string? DefaultSink { get; set; }

        public bool Success { get; set; }
    }

    private T Locked<T>(Func<T> func)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        pa_threaded_mainloop_lock(_loop);
        try
        {
            return func();
        }
        finally
        {
            pa_threaded_mainloop_unlock(_loop);
        }
    }

    private void Wait(nint operation)
    {
        if (operation == 0)
            return;
        while (pa_operation_get_state(operation) == PA_OPERATION_RUNNING)
            pa_threaded_mainloop_wait(_loop);
        pa_operation_unref(operation);
    }

    private Request Query(Func<nint, nint> start)
    {
        var request = new Request(_loop);
        var handle = GCHandle.Alloc(request);
        try
        {
            Locked(() =>
            {
                Wait(start(GCHandle.ToIntPtr(handle)));
                return 0;
            });
        }
        finally
        {
            handle.Free();
        }
        return request;
    }

    private List<SourceSnapshot> GetSources()
    {
        var sources = Query(h => pa_context_get_source_info_list(_context, &OnSourceInfo, h)).Sources;
        lock (_channels)
        {
            foreach (var s in sources)
            {
                _channels[s.Name] = s.Channels;
                _indexToName[s.Index] = s.Name;
            }
        }
        return sources;
    }

    private (string? Source, string? Sink) GetDefaults()
    {
        var r = Query(h => pa_context_get_server_info(_context, &OnServerInfo, h));
        return (r.DefaultSource, r.DefaultSink);
    }

    public IReadOnlyList<AudioDevice> GetCaptureDevices()
    {
        var defaults = GetDefaults();
        return GetSources()
            .Where(s => !s.IsMonitor)
            .Select(s => new AudioDevice(s.Name, s.Description, s.Name == defaults.Source))
            .ToList();
    }

    public AudioDevice? GetDefaultCaptureDevice()
    {
        var defaults = GetDefaults();
        var sources = GetSources();
        var source = sources.FirstOrDefault(s => s.Name == defaults.Source && !s.IsMonitor)
            ?? sources.FirstOrDefault(s => !s.IsMonitor);
        return source is null ? null : new AudioDevice(source.Name, source.Description, true);
    }

    public IReadOnlyList<AudioDevice> GetPlaybackDevices()
    {
        var defaults = GetDefaults();
        return Query(h => pa_context_get_sink_info_list(_context, &OnSinkInfo, h)).Sinks
            .Select(s => new AudioDevice(s.Name, s.Description, s.Name == defaults.Sink))
            .ToList();
    }

    public bool TryGetMute(string deviceId, out bool muted)
    {
        var source = GetSources().FirstOrDefault(s => s.Name == deviceId);
        muted = source?.Muted ?? false;
        return source is not null;
    }

    public bool TryGetVolume(string deviceId, out int volume)
    {
        var source = GetSources().FirstOrDefault(s => s.Name == deviceId);
        volume = source?.Volume ?? 0;
        return source is not null;
    }

    public bool TrySetMute(string deviceId, bool muted)
    {
        var result = Query(h => pa_context_set_source_mute_by_name(_context, deviceId, muted ? 1 : 0, &OnSuccess, h));
        if (!result.Success)
            Log.Warn(Source, $"Couldn't {(muted ? "mute" : "unmute")} '{deviceId}'");
        return result.Success;
    }

    public bool TrySetVolume(string deviceId, int volume)
    {
        byte channels;
        lock (_channels)
        {
            if (!_channels.TryGetValue(deviceId, out channels))
                channels = 0;
        }
        if (channels == 0)
        {
            GetSources();
            lock (_channels)
                channels = _channels.GetValueOrDefault(deviceId, (byte)1);
        }

        var cv = (pa_cvolume*)NativeMemory.AllocZeroed((nuint)sizeof(pa_cvolume));
        try
        {
            var raw = (uint)Math.Round(Math.Clamp(volume, 0, 100) / 100.0 * PA_VOLUME_NORM);
            pa_cvolume_set(cv, channels, raw);
            return Query(h => pa_context_set_source_volume_by_name(_context, deviceId, cv, &OnSuccess, h)).Success;
        }
        finally
        {
            NativeMemory.Free(cv);
        }
    }

    public ILevelMeter? CreateLevelMeter(string deviceId)
    {
        try
        {
            return new PulseLevelMeter(this, deviceId);
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Level meter unavailable: {ex.Message}");
            return null;
        }
    }

    // ------------------------------------------------------------------ Callbacks (main-loop thread)

    private static PulseAudioBackend Self(nint userdata) => (PulseAudioBackend)GCHandle.FromIntPtr(userdata).Target!;

    private static Request Req(nint userdata) => (Request)GCHandle.FromIntPtr(userdata).Target!;

    [UnmanagedCallersOnly]
    private static void OnContextState(nint context, nint userdata) =>
        pa_threaded_mainloop_signal(Self(userdata)._loop, 0);

    [UnmanagedCallersOnly]
    private static void OnSourceInfo(nint context, pa_source_info* info, int eol, nint userdata)
    {
        var request = Req(userdata);
        if (eol != 0 || info is null)
        {
            pa_threaded_mainloop_signal(request.Loop, 0);
            return;
        }
        request.Sources.Add(Snapshot(info));
    }

    private static SourceSnapshot Snapshot(pa_source_info* info) => new()
    {
        Name = Str(info->name) ?? string.Empty,
        Description = Str(info->description) ?? Str(info->name) ?? string.Empty,
        Index = info->index,
        Muted = info->mute != 0,
        Volume = (int)Math.Round(pa_cvolume_avg(&info->volume) * 100.0 / PA_VOLUME_NORM),
        Channels = info->volume.channels,
        IsMonitor = info->monitor_of_sink != PA_INVALID_INDEX,
    };

    [UnmanagedCallersOnly]
    private static void OnSinkInfo(nint context, pa_sink_info* info, int eol, nint userdata)
    {
        var request = Req(userdata);
        if (eol != 0 || info is null)
        {
            pa_threaded_mainloop_signal(request.Loop, 0);
            return;
        }
        request.Sinks.Add((Str(info->name) ?? string.Empty, Str(info->description) ?? string.Empty));
    }

    [UnmanagedCallersOnly]
    private static void OnServerInfo(nint context, pa_server_info* info, nint userdata)
    {
        var request = Req(userdata);
        if (info is not null)
        {
            request.DefaultSource = Str(info->default_source_name);
            request.DefaultSink = Str(info->default_sink_name);
        }
        pa_threaded_mainloop_signal(request.Loop, 0);
    }

    [UnmanagedCallersOnly]
    private static void OnSuccess(nint context, int success, nint userdata)
    {
        var request = Req(userdata);
        request.Success = success != 0;
        pa_threaded_mainloop_signal(request.Loop, 0);
    }

    [UnmanagedCallersOnly]
    private static void OnSubscription(nint context, uint type, uint index, nint userdata)
    {
        var self = Self(userdata);
        var facility = type & PA_SUBSCRIPTION_EVENT_FACILITY_MASK;
        var kind = type & PA_SUBSCRIPTION_EVENT_TYPE_MASK;

        if (facility == PA_SUBSCRIPTION_EVENT_SOURCE && kind == PA_SUBSCRIPTION_EVENT_CHANGE)
        {
            // Fetch the new mute/volume asynchronously (we're on the main-loop thread: no waiting here).
            var op = pa_context_get_source_info_by_index(context, index, &OnChangedSourceInfo, userdata);
            if (op != 0)
                pa_operation_unref(op);
            return;
        }

        if (facility == PA_SUBSCRIPTION_EVENT_SERVER || (facility == PA_SUBSCRIPTION_EVENT_SOURCE && kind is PA_SUBSCRIPTION_EVENT_NEW or PA_SUBSCRIPTION_EVENT_REMOVE))
            ThreadPool.QueueUserWorkItem(static s => s.DevicesChanged?.Invoke(s, EventArgs.Empty), self, preferLocal: false);
    }

    [UnmanagedCallersOnly]
    private static void OnChangedSourceInfo(nint context, pa_source_info* info, int eol, nint userdata)
    {
        if (eol != 0 || info is null || info->monitor_of_sink != PA_INVALID_INDEX)
            return;
        var self = Self(userdata);
        var snapshot = Snapshot(info);
        lock (self._channels)
        {
            self._channels[snapshot.Name] = snapshot.Channels;
            self._indexToName[snapshot.Index] = snapshot.Name;
        }
        var args = new AudioDeviceChangedEventArgs(snapshot.Name, snapshot.Muted, snapshot.Volume);
        ThreadPool.QueueUserWorkItem(static state => state.self.DeviceChanged?.Invoke(state.self, state.args), (self, args), preferLocal: false);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        pa_threaded_mainloop_lock(_loop);
        pa_context_disconnect(_context);
        pa_context_unref(_context);
        pa_threaded_mainloop_unlock(_loop);
        pa_threaded_mainloop_stop(_loop);
        pa_threaded_mainloop_free(_loop);
        _self.Free();
    }
}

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
            var spec = new pa_sample_spec { format = PA_SAMPLE_FLOAT32LE, rate = 25, channels = 1 };
            _stream = pa_stream_new(backend.Context, "MicMute activity indicator", &spec, 0);
            if (_stream == 0)
                throw new InvalidOperationException("pa_stream_new failed");
            pa_stream_set_read_callback(_stream, &OnRead, GCHandle.ToIntPtr(_self));
            var attr = new pa_buffer_attr { maxlength = uint.MaxValue, fragsize = sizeof(float), tlength = uint.MaxValue, prebuf = uint.MaxValue, minreq = uint.MaxValue };
            if (pa_stream_connect_record(_stream, sourceName, &attr, PA_STREAM_DONT_MOVE | PA_STREAM_PEAK_DETECT | PA_STREAM_ADJUST_LATENCY) < 0)
                throw new InvalidOperationException("pa_stream_connect_record failed");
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
            return;
        if (data is null)
        {
            if (bytes > 0)
                pa_stream_drop(stream);
            return;
        }
        var count = (int)(bytes / sizeof(float));
        var peak = 0f;
        var samples = (float*)data;
        for (var i = 0; i < count; i++)
            peak = Math.Max(peak, Math.Abs(samples[i]));
        pa_stream_drop(stream);
        self.LevelChanged?.Invoke(Math.Min((int)Math.Round(peak * 200), 100));
    }

    public void Dispose()
    {
        if (_stream == 0)
            return;
        pa_threaded_mainloop_lock(_backend.Loop);
        pa_stream_set_read_callback(_stream, null, 0);
        pa_stream_disconnect(_stream);
        pa_stream_unref(_stream);
        pa_threaded_mainloop_unlock(_backend.Loop);
        _stream = 0;
        _self.Free();
    }
}
