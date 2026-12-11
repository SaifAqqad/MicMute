using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core;

/// <summary>
/// Idle mute: muting after a while without keyboard or mouse input, without sound on the
/// microphone, or both, with the last seconds counted down on the overlay.
/// </summary>
public sealed partial class MicMuteService
{
    /// <summary>How many seconds before the idle mute the overlay starts counting down.</summary>
    private const int AfkCountdownSeconds = 10;

    /// <summary>How often the idle time is checked; every tick only while the countdown runs.</summary>
    private const int IdleTickMs = 250;

    private bool _wasIdle;
    private long _nextIdleCheckMs;
    private long _lastSoundMs;

    /// <summary>Set to 1 by the level meters' threads when they hear something; taken on the core thread.</summary>
    private int _soundHeard;

    /// <summary>No microphone of the profile has a level meter, so only input can tell.</summary>
    private bool _silenceUnknown;

    private int? _countdown;

    private void SetupIdle(ProfileConfig profile)
    {
        _wasIdle = false;
        _nextIdleCheckMs = 0;
        _lastSoundMs = _dispatcher.NowMs;
        _soundHeard = 0;
        _silenceUnknown = false;
        _countdown = null;

        var watched = _controllers.Where(c => !c.IsPushMode).ToList();
        if (profile.AfkTimeoutMs <= 0 || watched.Count == 0)
        {
            return;
        }

        if (profile.AfkTrigger != AfkTrigger.NoInput)
        {
            var threshold = profile.AfkSilenceThreshold;
            var meters = watched.Select(LevelMeterFor).OfType<ILevelMeter>().ToList();
            foreach (var meter in meters)
            {
                meter.LevelChanged += level =>
                {
                    if (level >= threshold)
                    {
                        Volatile.Write(ref _soundHeard, 1);
                    }
                };
            }

            if (meters.Count == 0)
            {
                _silenceUnknown = true;
                Log.Warn(Source, "Can't read the microphone level: the idle mute only watches keyboard and mouse input");
            }
        }

        _profileResources.Add(_dispatcher.Every(TimeSpan.FromMilliseconds(IdleTickMs), CheckIdle));
    }

    private void CheckIdle()
    {
        if (ActiveProfile is not { AfkTimeoutMs: > 0 } profile)
        {
            return;
        }

        var now = _dispatcher.NowMs;
        if (Interlocked.Exchange(ref _soundHeard, 0) == 1)
        {
            _lastSoundMs = now;
        }

        if (now < _nextIdleCheckMs || AwayFor(profile, now) is not { } away)
        {
            return;
        }

        // Asking the desktop for the idle time once a second is enough until the countdown is near.
        var remainingMs = profile.AfkTimeoutMs - (long)away.TotalMilliseconds;
        _nextIdleCheckMs = remainingMs > (AfkCountdownSeconds + 1) * 1000L ? now + 1000 : now;

        if (remainingMs > 0)
        {
            if (_wasIdle)
            {
                Log.Info(Source, "Idling ended");
            }

            _wasIdle = false;
            var counting = profile.AfkCountdown && remainingMs <= AfkCountdownSeconds * 1000L
                && _controllers.Any(c => !c.IsPushMode && c.State == MicState.Online);
            SetCountdown(counting ? (int)Math.Ceiling(remainingMs / 1000.0) : null);
            return;
        }

        SetCountdown(null);
        if (!_wasIdle)
        {
            Log.Info(Source, $"Detected idling for {away.TotalSeconds:0} s ({profile.AfkTrigger})");
        }

        _wasIdle = true;
        foreach (var controller in _controllers.Where(c => !c.IsPushMode))
        {
            controller.SetMuted(true);
        }
    }

    /// <summary>How long the user has been away by the profile's measure; null if that can't be told.</summary>
    private TimeSpan? AwayFor(ProfileConfig profile, long now)
    {
        var silent = TimeSpan.FromMilliseconds(now - _lastSoundMs);
        return (_silenceUnknown ? AfkTrigger.NoInput : profile.AfkTrigger) switch
        {
            AfkTrigger.Silence => silent,
            AfkTrigger.NoInputAndSilence => _platform.Idle?.GetIdleTime() is { } idle && idle < silent ? idle : silent,
            _ => _platform.Idle?.GetIdleTime(),
        };
    }

    private void SetCountdown(int? seconds)
    {
        if (seconds == _countdown)
        {
            return;
        }

        _countdown = seconds;
        if (_overlayActive)
        {
            _platform.Overlay?.SetCountdown(seconds);
        }
    }
}