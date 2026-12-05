using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Resources;
using MicMute.Platform.Linux.Audio.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static MicMute.Platform.Linux.Audio.PulseNative;

namespace MicMute.Platform.Linux.Audio;

/// <summary>
/// Feedback sounds through the sound server's sample cache: WAVs are uploaded once and played with
/// pa_context_play_sample on the chosen output, which starts in a few milliseconds. Other formats
/// (custom MP3/OGG/FLAC) are played with pw-play/paplay.
/// </summary>
public sealed unsafe class PulseSoundPlayer : ISoundPlayer
{
    private const string Source = "Sound";
    private readonly PulseAudioBackend _backend;
    private readonly Dictionary<string, string> _uploaded = []; // file key → sample name
    private readonly Lock _lock = new();

    public PulseSoundPlayer(PulseAudioBackend backend) => _backend = backend;

    public void Prepare(string? device)
    {
        foreach (var kind in Enum.GetValues<SoundKind>())
        {
            EnsureUploaded(kind, null);
        }
    }

    public void Play(SoundKind kind, string? customFile, string? device, int volume)
    {
        var sink = ResolveSink(device);
        var sample = EnsureUploaded(kind, customFile);
        if (sample is null)
        {
            if (customFile is not null)
            {
                PlayExternal(customFile, sink, volume);
            }

            return;
        }

        var paVolume = (uint)Math.Round(Math.Clamp(volume, 0, 100) / 100.0 * PA_VOLUME_NORM);
        pa_threaded_mainloop_lock(_backend.Loop);
        try
        {
            var op = pa_context_play_sample(_backend.Context, sample, sink, paVolume, null, 0);
            if (op != 0)
            {
                pa_operation_unref(op);
            }
        }
        finally
        {
            pa_threaded_mainloop_unlock(_backend.Loop);
        }
    }

    private string? ResolveSink(string? device)
    {
        if (string.IsNullOrWhiteSpace(device))
        {
            return null;
        }

        var sinks = _backend.GetPlaybackDevices();
        return (sinks.FirstOrDefault(s => s.Name.Equals(device, StringComparison.OrdinalIgnoreCase))
            ?? sinks.FirstOrDefault(s => s.Name.Contains(device, StringComparison.OrdinalIgnoreCase))
            ?? sinks.FirstOrDefault(s => s.Id == device))?.Id;
    }

    private string? EnsureUploaded(SoundKind kind, string? customFile)
    {
        var key = customFile ?? "builtin:" + kind;
        lock (_lock)
        {
            if (_uploaded.TryGetValue(key, out var existing))
            {
                return existing;
            }
        }

        try
        {
            if (customFile is not null && !customFile.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var bytes = customFile is null ? BuiltInResources.ReadSound(kind) : File.ReadAllBytes(customFile);
            var wav = WavFile.Parse(bytes);
            var pcm = wav.ToPcm16();
            var name = $"micmute-{BuiltInResources.SoundName(kind)}-{(uint)key.GetHashCode():x8}";
            Upload(name, wav.Channels, wav.SampleRate, pcm);
            lock (_lock)
            {
                _uploaded[key] = name;
            }

            return name;
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Can't load sound '{key}': {ex.Message}");
            return null;
        }
    }

    private void Upload(string name, int channels, int rate, short[] pcm)
    {
        pa_threaded_mainloop_lock(_backend.Loop);
        try
        {
            var spec = new PulseSampleSpec { format = PA_SAMPLE_S16LE, rate = (uint)rate, channels = (byte)channels };
            var stream = pa_stream_new(_backend.Context, name, &spec, 0);
            if (stream == 0)
            {
                throw new InvalidOperationException("pa_stream_new failed");
            }

            var length = (nuint)(pcm.Length * sizeof(short));
            if (pa_stream_connect_upload(stream, length) < 0)
            {
                pa_stream_unref(stream);
                throw new InvalidOperationException("pa_stream_connect_upload failed");
            }
            // Wait until the stream is ready, then write and finish.
            while (pa_stream_get_state(stream) is var state && state != PA_STREAM_READY)
            {
                if (state is PA_STREAM_FAILED or PA_STREAM_TERMINATED)
                {
                    pa_stream_unref(stream);
                    throw new InvalidOperationException("upload stream failed");
                }
                pa_threaded_mainloop_unlock(_backend.Loop);
                Thread.Sleep(2);
                pa_threaded_mainloop_lock(_backend.Loop);
            }
            fixed (short* data = pcm)
            {
                pa_stream_write(stream, data, length, 0, 0, PA_SEEK_RELATIVE);
            }

            pa_stream_finish_upload(stream);
            pa_stream_unref(stream);
        }
        finally
        {
            pa_threaded_mainloop_unlock(_backend.Loop);
        }
    }

    private static void PlayExternal(string file, string? sink, int volume)
    {
        try
        {
            var info = new ProcessStartInfo(File.Exists("/usr/bin/pw-play") ? "pw-play" : "paplay") { UseShellExecute = false };
            if (sink is not null)
            {
                info.ArgumentList.Add(info.FileName == "pw-play" ? "--target" : "--device");
                info.ArgumentList.Add(sink);
            }
            info.ArgumentList.Add("--volume");
            info.ArgumentList.Add(info.FileName == "pw-play"
                ? (volume / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                : ((int)(volume / 100.0 * 65536)).ToString(System.Globalization.CultureInfo.InvariantCulture));
            info.ArgumentList.Add(file);
            Process.Start(info)?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Can't play '{file}': {ex.Message}");
        }
    }

    public void Dispose()
    {
    }
}