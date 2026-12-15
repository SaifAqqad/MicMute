using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Platform.Windows.Audio.Interop;
using MicMute.Platform.Windows.Native;
using System.Runtime.InteropServices;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Audio;

/// <summary>
/// Polls the endpoint's peak meter, which only moves while something records from the microphone,
/// so it opens a <see cref="CoreAudioCaptureStream"/> of its own. Only while that can't get in
/// anyone's way: the microphone is live (muted, there's nothing to measure), someone is at the
/// computer (an open stream keeps Windows from going to sleep), and it isn't a Bluetooth headset.
/// Otherwise the level shows only while another app records, as Windows itself does.
/// </summary>
internal sealed class CoreAudioPeakMeter : ILevelMeter
{
    private const string Source = "CoreAudio";
    private const int PollMs = 30; // v1 polled at the device period (~10-30 ms)
    private const int CheckMs = 1000;

    /// <summary>No input for this long counts as away; shorter than the shortest sleep timeout Windows offers.</summary>
    private const uint AwayMs = 50_000;

    /// <summary>
    /// How long the stream stays open after it's no longer wanted, so push-to-talk doesn't open and
    /// close it on every press.
    /// </summary>
    private const int LingerMs = 3000;

    /// <summary>After a stream fails to open or stops, wait before trying again.</summary>
    private const int RetryMs = 10_000;

    private readonly CoreAudioBackend _backend;
    private readonly string _deviceId;
    private readonly IMMDevice _device;
    private readonly IAudioMeterInformation _meter;
    private readonly Timer _timer;
    private readonly Lock _lock = new();

    private CoreAudioCaptureStream? _stream;
    private bool? _bluetooth;
    private bool _disposed;
    private int _muted; // 0/1, written by the backend's change events
    private bool _away;
    private long _nextCheckMs;
    private long _wantedUntilMs;
    private long _retryAtMs;

    public CoreAudioPeakMeter(CoreAudioBackend backend, string deviceId, IMMDevice device, IAudioMeterInformation meter)
    {
        _backend = backend;
        _deviceId = deviceId;
        _device = device;
        _meter = meter;
        backend.DeviceChanged += OnDeviceChanged;
        _timer = new Timer(_ => Poll(), null, 0, PollMs);
    }

    public event Action<int>? LevelChanged;

    private void OnDeviceChanged(object? sender, AudioDeviceChangedEventArgs args)
    {
        if (args.DeviceId == _deviceId)
        {
            Volatile.Write(ref _muted, args.Muted ? 1 : 0);
        }
    }

    private void Poll()
    {
        // A late poll skips rather than draining the stream alongside the next one.
        if (!_lock.TryEnter())
        {
            return;
        }

        int? level = null;
        try
        {
            if (_disposed)
            {
                return;
            }

            UpdateStream(Environment.TickCount64);
            _stream?.Drain();
            if (_meter.GetPeakValue(out var peak) == 0)
            {
                level = Math.Min((int)Math.Round(peak * 200), 100);
            }
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"Peak meter failed: {ex.Message}");
        }
        finally
        {
            _lock.Exit();
        }

        if (level is { } value)
        {
            LevelChanged?.Invoke(value);
        }
    }

    /// <summary>Opens or closes the stream as the conditions in the class summary change. Under the lock.</summary>
    private void UpdateStream(long now)
    {
        // On the first poll rather than in the constructor: it goes through every device on the system.
        _bluetooth ??= IsBluetooth();
        if (_bluetooth == true)
        {
            return;
        }

        if (now >= _nextCheckMs)
        {
            // Change events cover mute instantly; this catches anything they missed.
            _nextCheckMs = now + CheckMs;
            if (_backend.TryGetMute(_deviceId, out var muted))
            {
                Volatile.Write(ref _muted, muted ? 1 : 0);
            }

            var input = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            _away = GetLastInputInfo(ref input) && (uint)Environment.TickCount - input.dwTime > AwayMs;
        }

        if (Volatile.Read(ref _muted) == 0 && !_away)
        {
            _wantedUntilMs = now + LingerMs;
        }

        if (_stream is { Failed: true })
        {
            CloseStream();
            _retryAtMs = now + RetryMs;
        }

        if (now >= _wantedUntilMs)
        {
            CloseStream();
        }
        else if (_stream is null && now >= _retryAtMs)
        {
            _stream = CoreAudioCaptureStream.TryOpen(_device, _backend.DefaultRenderDevice());
            if (_stream is null)
            {
                _retryAtMs = now + RetryMs;
            }
        }
    }

    private bool IsBluetooth()
    {
        try
        {
            if (BluetoothEndpoint.Is(_device))
            {
                Log.Info(Source, "Bluetooth microphone: its level only shows while another app records, to keep the headset in stereo mode");
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"Can't tell whether the microphone is Bluetooth: {ex.Message}");
        }

        return false;
    }

    private void CloseStream()
    {
        _stream?.Dispose();
        _stream = null;
    }

    public void Dispose()
    {
        _backend.DeviceChanged -= OnDeviceChanged;
        _timer.Dispose();
        lock (_lock)
        {
            _disposed = true;
            CloseStream();
        }
    }
}