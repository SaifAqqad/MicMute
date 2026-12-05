using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Audio.Interop;
using MicMute.Platform.Windows.Native;
using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Audio;

/// <summary>Feedback sounds via waveOut (selectable output device, embedded or custom WAV files).</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WaveOutSoundPlayer : ISoundPlayer
{
    private readonly Dictionary<string, WavFile> _cache = [];
    private readonly Lock _lock = new();
    private Playback? _current;

    public void Prepare(string? device)
    {
        foreach (var kind in Enum.GetValues<SoundKind>())
        {
            Load(kind, null);
        }
    }

    public void Play(SoundKind kind, string? customFile, string? device, int volume)
    {
        var wav = Load(kind, customFile);
        if (wav is null)
        {
            return;
        }

        ThreadPool.QueueUserWorkItem(_ => PlayBlocking(wav, device, volume));
    }

    private WavFile? Load(SoundKind kind, string? customFile)
    {
        var key = customFile ?? kind.ToString();
        lock (_lock)
        {
            if (_cache.TryGetValue(key, out var cached))
            {
                return cached;
            }
        }
        try
        {
            var bytes = customFile is not null && customFile.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                ? File.ReadAllBytes(customFile)
                : BuiltInResources.ReadSound(kind);
            var wav = WavFile.Parse(bytes);
            lock (_lock)
            {
                _cache[key] = wav;
            }

            return wav;
        }
        catch (Exception ex)
        {
            Log.Warn("Sound", $"Can't load sound: {ex.Message}");
            return null;
        }
    }

    private void PlayBlocking(WavFile wav, string? device, int volume)
    {
        lock (_lock)
        {
            var pcm = wav.ToPcm16();
            var scale = Math.Clamp(volume, 0, 100) / 100.0;
            if (scale < 1)
            {
                for (var i = 0; i < pcm.Length; i++)
                {
                    pcm[i] = (short)(pcm[i] * scale);
                }
            }

            Stop(); // a new sound silences the previous one (v1)

            var format = new WAVEFORMATEX
            {
                wFormatTag = 1,
                nChannels = (ushort)wav.Channels,
                nSamplesPerSec = (uint)wav.SampleRate,
                wBitsPerSample = 16,
                nBlockAlign = (ushort)(wav.Channels * 2),
                nAvgBytesPerSec = (uint)(wav.SampleRate * wav.Channels * 2),
            };
            nint opened;
            if (waveOutOpen(&opened, FindDevice(device), &format, 0, 0, 0) != 0)
            {
                return;
            }

            var buffer = Marshal.AllocHGlobal(pcm.Length * 2);
            Marshal.Copy(pcm, 0, buffer, pcm.Length);
            var header = (WAVEHDR*)NativeMemory.AllocZeroed((nuint)sizeof(WAVEHDR));
            header->lpData = buffer;
            header->dwBufferLength = (uint)(pcm.Length * 2);
            var playback = new Playback(opened, header, buffer);
            _current = playback;
            waveOutPrepareHeader(opened, header, (uint)sizeof(WAVEHDR));
            waveOutWrite(opened, header, (uint)sizeof(WAVEHDR));
            var duration = pcm.Length * 1000 / Math.Max(1, wav.SampleRate * wav.Channels);
            _ = Task.Delay(duration + 500).ContinueWith(_ => Finish(playback), TaskScheduler.Default);
        }
    }

    /// <summary>Closes a finished sound, unless a newer one already replaced (and closed) it.</summary>
    private void Finish(Playback playback)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_current, playback))
            {
                Stop();
            }
        }
    }

    /// <summary>
    /// Stops and releases the current sound. Must hold <see cref="_lock"/>. waveOutReset returns the
    /// buffer to us before it's unprepared and freed, so the driver never reads freed memory, even
    /// when playback started late (Bluetooth, a device waking up).
    /// </summary>
    private void Stop()
    {
        if (_current is not { } playback)
        {
            return;
        }

        _current = null;
        waveOutReset(playback.Device);
        waveOutUnprepareHeader(playback.Device, playback.Header, (uint)sizeof(WAVEHDR));
        waveOutClose(playback.Device);
        NativeMemory.Free(playback.Header);
        Marshal.FreeHGlobal(playback.Buffer);
    }

    private static uint FindDevice(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return uint.MaxValue; // WAVE_MAPPER
        }

        var count = waveOutGetNumDevs();
        for (uint i = 0; i < count; i++)
        {
            WAVEOUTCAPSW caps;
            if (waveOutGetDevCapsW(i, &caps, (uint)sizeof(WAVEOUTCAPSW)) != 0)
            {
                continue;
            }

            var deviceName = new string(caps.szPname);
            // MME names are cut to 31 characters, so match either way round.
            if (name.Contains(deviceName, StringComparison.OrdinalIgnoreCase) || deviceName.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return uint.MaxValue;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            Stop();
        }
    }

    /// <summary>An open waveOut device with the one buffer it's playing.</summary>
    private sealed class Playback(nint device, WAVEHDR* header, nint buffer)
    {
        public nint Device { get; } = device;

        public WAVEHDR* Header { get; } = header;

        public nint Buffer { get; } = buffer;
    }

    [LibraryImport("winmm.dll")] private static partial uint waveOutGetNumDevs();
    [LibraryImport("winmm.dll")] private static partial uint waveOutGetDevCapsW(nuint device, WAVEOUTCAPSW* caps, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutOpen(nint* handle, uint device, WAVEFORMATEX* format, nint callback, nint instance, uint flags);
    [LibraryImport("winmm.dll")] private static partial uint waveOutPrepareHeader(nint handle, WAVEHDR* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutUnprepareHeader(nint handle, WAVEHDR* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutWrite(nint handle, WAVEHDR* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutReset(nint handle);
    [LibraryImport("winmm.dll")] private static partial uint waveOutClose(nint handle);
}