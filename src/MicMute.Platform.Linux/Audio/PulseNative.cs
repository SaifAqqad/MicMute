using MicMute.Platform.Linux.Audio.Native;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Audio;

/// <summary>libpulse bindings (works on PipeWire through pipewire-pulse and on PulseAudio).</summary>
internal static unsafe partial class PulseNative
{
    private const string Lib = "libpulse.so.0";

    public const uint PA_VOLUME_NORM = 0x10000;
    public const int PA_CHANNELS_MAX = 32;
    public const uint PA_INVALID_INDEX = uint.MaxValue;

    // pa_context_state_t
    public const int PA_CONTEXT_READY = 4;
    public const int PA_CONTEXT_FAILED = 5;
    public const int PA_CONTEXT_TERMINATED = 6;

    // pa_operation_state_t
    public const int PA_OPERATION_RUNNING = 0;

    // pa_subscription_mask_t / event types
    public const uint PA_SUBSCRIPTION_MASK_SINK = 0x0001;
    public const uint PA_SUBSCRIPTION_MASK_SOURCE = 0x0002;
    public const uint PA_SUBSCRIPTION_MASK_SERVER = 0x0080;
    public const uint PA_SUBSCRIPTION_EVENT_FACILITY_MASK = 0x000F;
    public const uint PA_SUBSCRIPTION_EVENT_SINK = 0x0000;
    public const uint PA_SUBSCRIPTION_EVENT_SOURCE = 0x0001;
    public const uint PA_SUBSCRIPTION_EVENT_SERVER = 0x0007;
    public const uint PA_SUBSCRIPTION_EVENT_TYPE_MASK = 0x0030;
    public const uint PA_SUBSCRIPTION_EVENT_NEW = 0x0000;
    public const uint PA_SUBSCRIPTION_EVENT_CHANGE = 0x0010;
    public const uint PA_SUBSCRIPTION_EVENT_REMOVE = 0x0020;

    // Streams
    public const int PA_SAMPLE_S16LE = 3;
    public const int PA_SAMPLE_FLOAT32LE = 5;
    public const uint PA_STREAM_DONT_MOVE = 0x0200;
    public const uint PA_STREAM_PEAK_DETECT = 0x0800;
    public const uint PA_STREAM_ADJUST_LATENCY = 0x2000;
    public const int PA_STREAM_READY = 2;
    public const int PA_STREAM_FAILED = 3;
    public const int PA_STREAM_TERMINATED = 4;
    public const int PA_SEEK_RELATIVE = 0;

    // Threaded main loop
    [LibraryImport(Lib)] public static partial nint pa_threaded_mainloop_new();
    [LibraryImport(Lib)] public static partial int pa_threaded_mainloop_start(nint m);
    [LibraryImport(Lib)] public static partial void pa_threaded_mainloop_stop(nint m);
    [LibraryImport(Lib)] public static partial void pa_threaded_mainloop_free(nint m);
    [LibraryImport(Lib)] public static partial void pa_threaded_mainloop_lock(nint m);
    [LibraryImport(Lib)] public static partial void pa_threaded_mainloop_unlock(nint m);
    [LibraryImport(Lib)] public static partial void pa_threaded_mainloop_wait(nint m);
    [LibraryImport(Lib)] public static partial void pa_threaded_mainloop_signal(nint m, int waitForAccept);
    [LibraryImport(Lib)] public static partial nint pa_threaded_mainloop_get_api(nint m);
    [LibraryImport(Lib)] public static partial int pa_threaded_mainloop_in_thread(nint m);

    // Context
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint pa_context_new(nint api, string name);
    [LibraryImport(Lib)] public static partial int pa_context_connect(nint c, nint server, int flags, nint api);
    [LibraryImport(Lib)] public static partial void pa_context_disconnect(nint c);
    [LibraryImport(Lib)] public static partial void pa_context_unref(nint c);
    [LibraryImport(Lib)] public static partial int pa_context_get_state(nint c);
    [LibraryImport(Lib)] public static partial int pa_context_errno(nint c);
    [LibraryImport(Lib)] public static partial void pa_context_set_state_callback(nint c, delegate* unmanaged<nint, nint, void> cb, nint userdata);
    [LibraryImport(Lib)] public static partial void pa_context_set_subscribe_callback(nint c, delegate* unmanaged<nint, uint, uint, nint, void> cb, nint userdata);
    [LibraryImport(Lib)] public static partial nint pa_context_subscribe(nint c, uint mask, delegate* unmanaged<nint, int, nint, void> cb, nint userdata);

    [LibraryImport(Lib)] public static partial nint pa_context_get_server_info(nint c, delegate* unmanaged<nint, PulseServerInfo*, nint, void> cb, nint userdata);
    [LibraryImport(Lib)] public static partial nint pa_context_get_source_info_list(nint c, delegate* unmanaged<nint, PulseSourceInfo*, int, nint, void> cb, nint userdata);
    [LibraryImport(Lib)] public static partial nint pa_context_get_source_info_by_index(nint c, uint idx, delegate* unmanaged<nint, PulseSourceInfo*, int, nint, void> cb, nint userdata);
    [LibraryImport(Lib)] public static partial nint pa_context_get_sink_info_list(nint c, delegate* unmanaged<nint, PulseSinkInfo*, int, nint, void> cb, nint userdata);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint pa_context_set_source_mute_by_name(nint c, string name, int mute, delegate* unmanaged<nint, int, nint, void> cb, nint userdata);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint pa_context_set_source_volume_by_name(nint c, string name, PulseCVolume* volume, delegate* unmanaged<nint, int, nint, void> cb, nint userdata);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint pa_context_play_sample(nint c, string name, string? dev, uint volume, delegate* unmanaged<nint, int, nint, void> cb, nint userdata);

    // Operations
    [LibraryImport(Lib)] public static partial int pa_operation_get_state(nint o);
    [LibraryImport(Lib)] public static partial void pa_operation_unref(nint o);

    // Volumes
    [LibraryImport(Lib)] public static partial PulseCVolume* pa_cvolume_set(PulseCVolume* a, uint channels, uint v);
    [LibraryImport(Lib)] public static partial uint pa_cvolume_avg(PulseCVolume* a);

    // Streams
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint pa_stream_new(nint c, string name, PulseSampleSpec* ss, nint map);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial int pa_stream_connect_record(nint s, string? dev, PulseBufferAttr* attr, uint flags);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial int pa_stream_connect_upload(nint s, nuint length);
    [LibraryImport(Lib)] public static partial int pa_stream_finish_upload(nint s);
    [LibraryImport(Lib)] public static partial int pa_stream_write(nint s, void* data, nuint nbytes, nint freeCb, long offset, int seek);
    [LibraryImport(Lib)] public static partial int pa_stream_disconnect(nint s);
    [LibraryImport(Lib)] public static partial void pa_stream_unref(nint s);
    [LibraryImport(Lib)] public static partial int pa_stream_get_state(nint s);
    [LibraryImport(Lib)] public static partial void pa_stream_set_read_callback(nint s, delegate* unmanaged<nint, nuint, nint, void> cb, nint userdata);
    [LibraryImport(Lib)] public static partial void pa_stream_set_state_callback(nint s, delegate* unmanaged<nint, nint, void> cb, nint userdata);
    [LibraryImport(Lib)] public static partial int pa_stream_peek(nint s, void** data, nuint* nbytes);
    [LibraryImport(Lib)] public static partial int pa_stream_drop(nint s);

    public static string? Str(byte* p) => p is null ? null : Marshal.PtrToStringUTF8((nint)p);

    public static bool IsAvailable()
    {
        try
        {
            return NativeLibrary.TryLoad(Lib, out var handle) && handle != 0;
        }
        catch
        {
            return false;
        }
    }
}
