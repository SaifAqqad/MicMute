using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Audio.Interop;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Audio.Interop.ComNative;

namespace MicMute.Platform.Windows.Audio;

/// <summary>
/// Feedback sounds on a selectable output device. One stream stays open and keeps playing silence for a
/// while after each sound: opening the device for every sound cuts off or clicks at its start.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiSoundPlayer : ISoundPlayer
{
    private const string Source = "Sound";

    /// <summary>
    /// How long the stream keeps running after a sound. Long enough for repeated push-to-talk; not
    /// forever, since a running stream keeps Windows from going to sleep.
    /// </summary>
    private const int LingerMs = 10_000;

    /// <summary>Silence before the first sound on a stopped device, which would swallow its attack.</summary>
    private const double LeadInSeconds = 0.02;

    /// <summary>Fade of a sound that a new one replaces, so cutting it off doesn't click.</summary>
    private const double FadeSeconds = 0.005;

    private readonly Queue<Request> _requests = [];
    private readonly Lock _lock = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private bool _disposed;

    // The rest belongs to the playback thread.
    private readonly Dictionary<string, float[]> _sounds = [];
    private IMMDeviceEnumerator? _enumerator;
    private CoreAudioRenderStream? _stream;
    private string? _openedFor;
    private bool _foundByName;
    private Voice? _voice;
    private Voice? _fading;
    private long _stopAtMs;

    public WasapiSoundPlayer()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Sound feedback", Priority = ThreadPriority.Highest };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    public void Prepare(string? device, int volume) => Post(new Request(null, null, device, 0));

    public void Play(SoundKind kind, string? customFile, string? device, int volume) =>
        Post(new Request(kind, customFile, device, Math.Clamp(volume, 0, 100) / 100f));

    private void Post(Request request)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _requests.Enqueue(request);
        }

        _wake.Set();
    }

    private void Run()
    {
        while (true)
        {
            Request? request;
            lock (_lock)
            {
                if (_disposed)
                {
                    break;
                }

                _requests.TryDequeue(out request);
            }

            try
            {
                if (request is not null)
                {
                    Handle(request);
                }
                else if (_stream is { IsRunning: true } stream)
                {
                    KeepPlaying(stream);
                }
                else
                {
                    _wake.WaitOne();
                }
            }
            catch (Exception ex)
            {
                Log.Warn(Source, $"Can't play sounds: {ex.Message}");
                Close();
            }
        }

        Close();
    }

    private void KeepPlaying(CoreAudioRenderStream stream)
    {
        // A stream whose device disappeared stops signaling, hence the timeout.
        if (WaitHandle.WaitAny([_wake, stream.NeedsData], 200) == 0)
        {
            return;
        }

        if (_voice is null && _fading is null && Environment.TickCount64 >= _stopAtMs)
        {
            stream.Stop();
        }
        else if (!stream.Fill(Mix))
        {
            // Unplugged or reconfigured in the middle of a sound: the next one opens the device again.
            Close();
        }
    }

    private void Handle(Request request)
    {
        // Twice, because a stream that was fine last time may turn out to be gone only when it's used.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (Open(request.Device) is not { } stream)
            {
                return;
            }

            if (request.Kind is { } kind)
            {
                if (Load(kind, request.CustomFile, stream.SampleRate) is not { } samples)
                {
                    return;
                }

                _fading = _voice; // a new sound silences the previous one (v1)
                _fading?.FadeOut((int)(FadeSeconds * stream.SampleRate));
                _voice = new Voice(samples, request.Volume, stream.IsRunning ? 0 : (int)(LeadInSeconds * stream.SampleRate));
            }
            else
            {
                foreach (var builtIn in Enum.GetValues<SoundKind>())
                {
                    Load(builtIn, null, stream.SampleRate);
                }
            }

            _stopAtMs = Environment.TickCount64 + LingerMs;
            if (stream.IsRunning ? stream.Fill(Mix) : stream.Start(Mix))
            {
                return;
            }

            Close();
        }

        Log.Warn(Source, "The playback device isn't available");
    }

    private void Mix(Span<float> stereo)
    {
        if (_fading?.AddTo(stereo) == false)
        {
            _fading = null;
        }

        if (_voice?.AddTo(stereo) == false)
        {
            _voice = null;
            _stopAtMs = Environment.TickCount64 + LingerMs;
        }
    }

    /// <summary>The stream for a device name; null means the system default, which may have changed since.</summary>
    private CoreAudioRenderStream? Open(string? name)
    {
        // A device found by name stays the right one until it's unplugged, which closes the stream.
        if (_stream is { } current && _foundByName && _openedFor == name)
        {
            return current;
        }

        if (_enumerator is null)
        {
            Marshal.ThrowExceptionForHR(CoCreateInstance(CLSID_MMDeviceEnumerator, 0, CLSCTX_ALL, IID_IMMDeviceEnumerator, out var pointer));
            _enumerator = Wrap<IMMDeviceEnumerator>(pointer);
        }

        var device = string.IsNullOrWhiteSpace(name) ? null : FindDevice(_enumerator, name);
        _foundByName = device is not null;
        _openedFor = name;
        if (device is null && _enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eConsole, out device) != 0)
        {
            Close();
            Log.Debug(Source, "There's no playback device");
            return null;
        }

        if (device!.GetId(out var id) != 0)
        {
            return null;
        }

        if (_stream?.DeviceId != id)
        {
            Close();
            _stream = CoreAudioRenderStream.TryOpen(device, id);
        }

        return _stream;
    }

    private static IMMDevice? FindDevice(IMMDeviceEnumerator enumerator, string name)
    {
        if (enumerator.EnumAudioEndpoints(EDataFlow.eRender, DEVICE_STATE_ACTIVE, out var devices) != 0)
        {
            return null;
        }

        IMMDevice? partial = null;
        devices.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            if (devices.Item(i, out var device) != 0 || CoreAudioBackend.FriendlyName(device) is not { Length: > 0 } deviceName)
            {
                continue;
            }

            if (deviceName.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return device;
            }

            // Names saved by older versions can be cut short, so match either way round.
            if (name.Contains(deviceName, StringComparison.OrdinalIgnoreCase) || deviceName.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                partial ??= device;
            }
        }

        return partial;
    }

    private float[]? Load(SoundKind kind, string? customFile, int sampleRate)
    {
        var key = $"{sampleRate}|{customFile ?? kind.ToString()}";
        if (_sounds.TryGetValue(key, out var cached))
        {
            return cached;
        }

        try
        {
            var bytes = customFile is not null && customFile.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                ? File.ReadAllBytes(customFile)
                : BuiltInResources.ReadSound(kind);
            var wav = WavFile.Parse(bytes);
            return _sounds[key] = Resampler.Convert(wav.ToStereo(), 2, wav.SampleRate, sampleRate);
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Can't load sound: {ex.Message}");
            return null;
        }
    }

    private void Close()
    {
        _stream?.Dispose();
        _stream = null;
        _voice = null;
        _fading = null;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _wake.Set();
        if (_thread.Join(1000))
        {
            _wake.Dispose();
        }
    }

    /// <summary>A sound to play, or with no kind, a device to get ready.</summary>
    private sealed record Request(SoundKind? Kind, string? CustomFile, string? Device, float Volume);

    /// <summary>A sound being played.</summary>
    private sealed class Voice(float[] samples, float volume, int delayFrames)
    {
        private int _position = -delayFrames * 2;
        private int _fadeLength;
        private int _fadeLeft;

        public void FadeOut(int frames) => _fadeLength = _fadeLeft = frames;

        /// <summary>Adds the next part of the sound; false once it's over.</summary>
        public bool AddTo(Span<float> stereo)
        {
            for (var i = 0; i < stereo.Length; i += 2, _position += 2)
            {
                if (_position >= samples.Length || (_fadeLength > 0 && _fadeLeft == 0))
                {
                    return false;
                }

                var gain = _fadeLength > 0 ? volume * _fadeLeft-- / _fadeLength : volume;
                if (_position >= 0)
                {
                    stereo[i] += samples[_position] * gain;
                    stereo[i + 1] += samples[_position + 1] * gain;
                }
            }

            return true;
        }
    }
}