using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Native;
using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>Feedback sounds via waveOut (selectable output device, embedded or custom WAV files).</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WaveOutSoundPlayer : ISoundPlayer
{
    private readonly Dictionary<string, WavFile> _cache = [];
    private nint _device;
    private string? _deviceName;
    private readonly Lock _lock = new();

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

            if (_device != 0 && _deviceName != device)
            {
                waveOutReset(_device);
                waveOutClose(_device);
                _device = 0;
            }

            var format = new WAVEFORMATEX
            {
                wFormatTag = 1,
                nChannels = (ushort)wav.Channels,
                nSamplesPerSec = (uint)wav.SampleRate,
                wBitsPerSample = 16,
                nBlockAlign = (ushort)(wav.Channels * 2),
                nAvgBytesPerSec = (uint)(wav.SampleRate * wav.Channels * 2),
            };
            if (_device != 0)
            {
                waveOutReset(_device); // a new sound silences the previous one (v1)
                waveOutClose(_device);
                _device = 0;
            }
            nint opened;
            if (waveOutOpen(&opened, FindDevice(device), &format, 0, 0, 0) != 0)
            {
                return;
            }

            var handle = opened;
            _device = handle;
            _deviceName = device;

            var buffer = Marshal.AllocHGlobal(pcm.Length * 2);
            Marshal.Copy(pcm, 0, buffer, pcm.Length);
            var header = (WAVEHDR*)NativeMemory.AllocZeroed((nuint)sizeof(WAVEHDR));
            header->lpData = buffer;
            header->dwBufferLength = (uint)(pcm.Length * 2);
            waveOutPrepareHeader(handle, header, (uint)sizeof(WAVEHDR));
            waveOutWrite(handle, header, (uint)sizeof(WAVEHDR));
            var duration = pcm.Length * 1000 / Math.Max(1, wav.SampleRate * wav.Channels);
            Task.Delay(duration + 200).ContinueWith(_ =>
            {
                waveOutUnprepareHeader(handle, header, (uint)sizeof(WAVEHDR));
                NativeMemory.Free(header);
                Marshal.FreeHGlobal(buffer);
            });
        }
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
        if (_device != 0)
        {
            waveOutClose(_device);
        }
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