using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Runtime;
using RentADeveloper.ResXLocalization;

namespace MicMute.Core.Microphones;

/// <summary>
/// Mute logic for one configured microphone: toggle, separate, push-to-talk/mute, auto,
/// force state, volume lock and unavailable-device recovery. All methods run on the core dispatcher.
/// </summary>
public sealed class MicrophoneController : IDisposable
{
    private const string Source = "Microphone";
    private readonly IMicrophoneTarget _target;
    private readonly IDispatcher _dispatcher;
    private IDisposable? _pendingRelease;
    private long _pressedAt;
    private bool _autoHolding;
    private bool _enabled;

    public MicrophoneController(MicrophoneConfig config, IMicrophoneTarget target, ControllerOptions options, IDispatcher dispatcher)
    {
        Config = config;
        _target = target;
        Options = options;
        _dispatcher = dispatcher;
        _target.Changed += OnTargetChanged;
        _target.DevicesChanged += OnDevicesChanged;
    }

    public MicrophoneConfig Config { get; }

    public ControllerOptions Options { get; }

    public IMicrophoneTarget Target => _target;

    public MicState State { get; private set; } = MicState.Online;

    public bool IsPushMode => Config.IsPushMode;

    public bool IsAuto => Config.Mode == HotkeyMode.Auto;

    /// <summary>Auto: the hotkey is held down to talk (or to mute) for now, and its release puts the state back.</summary>
    public bool IsHolding => _autoHolding;

    /// <summary>The state while the hotkey is not held (PTT: muted, PTM: unmuted; Auto by its hold action).</summary>
    public bool IdleMuted => !Config.MutesWhileHeld;

    public string ShortName => _target.ShortName;

    public string FullName => _target.FullName;

    /// <summary>"Headset Microphone Muted" (names longer than 14 chars are cut like v1).</summary>
    public string StateText
    {
        get
        {
            var name = ShortName.Length > 14 ? ShortName[..12] + "…" : ShortName;
            return State switch
            {
                MicState.Muted => Localizer.Current.Get(StringsKeys.status_named_muted, MessageArguments.FromValues(name)),
                MicState.Online => Localizer.Current.Get(StringsKeys.status_named_online, MessageArguments.FromValues(name)),
                _ => Localizer.Current.Get(StringsKeys.status_named_unavailable, MessageArguments.FromValues(name)),
            };
        }
    }

    /// <summary>"Muted", "Online" or "Unavailable" in the interface language.</summary>
    public static string StateWord(MicState state) => state switch
    {
        MicState.Muted => Localizer.Current.Get(StringsKeys.state_muted),
        MicState.Online => Localizer.Current.Get(StringsKeys.state_online),
        _ => Localizer.Current.Get(StringsKeys.state_unavailable),
    };

    /// <summary>"Microphone Muted": the state without naming the microphone.</summary>
    public static string MicrophoneStateText(MicState state) => state switch
    {
        MicState.Muted => Localizer.Current.Get(StringsKeys.status_microphone_muted),
        MicState.Online => Localizer.Current.Get(StringsKeys.status_microphone_online),
        _ => Localizer.Current.Get(StringsKeys.status_microphone_unavailable),
    };

    public event Action<MicrophoneController, MicStateChange>? StateChanged;

    /// <summary>
    /// Reads the current state, puts push-mode mics in their idle state and applies the volume lock.
    /// Auto waits for a hotkey: a fresh install defaults to it, and muting a microphone the user has
    /// no key to unmute yet would only confuse them. <paramref name="keepState"/> (settings saved
    /// without changing how this microphone's hotkey works) leaves an Auto microphone as it is: it
    /// was toggled there, and unlike push-to-talk its idle state isn't what the user last asked for.
    /// </summary>
    public void Enable(bool muteOnStartup, bool keepState = false)
    {
        _enabled = true;
        if (Options.VolumeLock is { } volume)
        {
            _target.SetVolume(volume);
        }

        if (IsPushMode && (!IsAuto || (Config.HasHotkeys && !keepState)))
        {
            Apply(IdleMuted, hotkeyTriggered: false, feedback: false, notifyIfUnchanged: true);
        }
        else if (muteOnStartup)
        {
            Apply(true, hotkeyTriggered: false, feedback: false, notifyIfUnchanged: true);
        }
        else
        {
            Refresh();
        }
    }

    public void Disable()
    {
        _enabled = false;
        _pendingRelease?.Dispose();
        _pendingRelease = null;
    }

    /// <summary>Re-reads the state from the device and notifies listeners.</summary>
    public void Refresh()
    {
        var muted = _target.GetMuted();
        State = muted is null ? MicState.Unavailable : muted.Value ? MicState.Muted : MicState.Online;
        StateChanged?.Invoke(this, new MicStateChange(State, false, false));
    }

    /// <summary>Handles a hotkey event for this microphone.</summary>
    public void OnHotkey(HotkeyRole role, HotkeyEventKind kind, long timestampMs, bool feedback = true)
    {
        if (!_enabled)
        {
            return;
        }

        switch (Config.Mode)
        {
            case HotkeyMode.Separate:
                if (kind == HotkeyEventKind.Pressed)
                {
                    SetMuted(role == HotkeyRole.Mute, true, feedback);
                }

                break;
            case HotkeyMode.Toggle:
                if (kind == HotkeyEventKind.Pressed)
                {
                    Toggle(true, feedback);
                }

                break;
            default:
                if (kind == HotkeyEventKind.Pressed)
                {
                    PushPressed(timestampMs, feedback);
                }
                else
                {
                    PushReleased(timestampMs, feedback);
                }

                break;
        }
    }

    public void Toggle(bool hotkeyTriggered = true, bool feedback = true)
    {
        var target = State != MicState.Muted;
        if (State == MicState.Unavailable)
        {
            target = !(_target.GetMuted() ?? false);
        }

        SetMuted(target, hotkeyTriggered, feedback);
    }

    public void SetMuted(bool muted, bool hotkeyTriggered = true, bool feedback = true)
    {
        _pendingRelease?.Dispose();
        _pendingRelease = null;
        Apply(muted, hotkeyTriggered, feedback, notifyIfUnchanged: false);
    }

    /// <summary>Push-to-talk/mute key went down (also used by "micmute ptt press").</summary>
    public void PushPressed(long timestampMs, bool feedback = true)
    {
        _pendingRelease?.Dispose();
        _pendingRelease = null;
        _pressedAt = timestampMs;

        if (!IsAuto)
        {
            Apply(!IdleMuted, true, feedback, notifyIfUnchanged: false);
            return;
        }

        // Auto: toggle now; if that returned to idle, we're done. Otherwise decide on release.
        Toggle(true, feedback);
        _autoHolding = State != MicState.Unavailable && (State == MicState.Muted) != IdleMuted;
    }

    public void PushReleased(long timestampMs, bool feedback = true)
    {
        if (IsAuto)
        {
            if (!_autoHolding)
            {
                return;
            }

            _autoHolding = false;
            if (timestampMs - _pressedAt < Options.TapThresholdMs)
            {
                return; // short press: stays toggled
            }
        }

        void Release()
        {
            _pendingRelease = null;
            if (_enabled)
            {
                Apply(IdleMuted, true, feedback, notifyIfUnchanged: false);
            }
        }

        _pendingRelease?.Dispose();
        if (Options.ReleaseDelayMs > 0)
        {
            _pendingRelease = _dispatcher.Schedule(TimeSpan.FromMilliseconds(Options.ReleaseDelayMs), Release);
        }
        else
        {
            Release();
        }
    }

    private void Apply(bool muted, bool hotkeyTriggered, bool feedback, bool notifyIfUnchanged)
    {
        if (State == MicState.Unavailable)
        {
            Log.Info(Source, $"Attempting reset: {FullName}");
            _target.Reset();
        }

        var desired = muted ? MicState.Muted : MicState.Online;
        if (desired == State && !notifyIfUnchanged)
        {
            return;
        }

        // Set the state first: backends may echo our own change synchronously, and the echo
        // must not be mistaken for an external change.
        var previous = State;
        State = desired;
        if (!_target.SetMuted(muted))
        {
            State = MicState.Unavailable;
            Log.Warn(Source, $"{FullName} is unavailable");
            if (previous != MicState.Unavailable || notifyIfUnchanged)
            {
                StateChanged?.Invoke(this, new MicStateChange(State, hotkeyTriggered, false));
            }

            return;
        }

        if (previous != desired || notifyIfUnchanged)
        {
            StateChanged?.Invoke(this, new MicStateChange(State, hotkeyTriggered, feedback && hotkeyTriggered));
        }
    }

    private void OnTargetChanged(bool muted, int? volume) => _dispatcher.Post(() =>
    {
        if (!_enabled)
        {
            return;
        }

        if (Options.VolumeLock is { } locked && volume is { } current && current != locked)
        {
            Log.Debug(Source, $"Volume lock: {current}% → {locked}%");
            _target.SetVolume(locked);
        }

        var external = muted ? MicState.Muted : MicState.Online;
        if (external == State)
        {
            return;
        }

        // Events are delivered asynchronously, so this may be the echo of an earlier change of ours
        // (e.g. the unmute of a push-to-talk press arriving after the release muted again).
        if (State != MicState.Unavailable && !_target.AnyDeviceIs(muted))
        {
            return;
        }

        if (Options.ForceState && State != MicState.Unavailable)
        {
            Log.Debug(Source, $"Force state: reverting external change on {FullName}");
            _target.SetMuted(State == MicState.Muted);
            return;
        }

        State = external;
        if (_target.IsMulti)
        {
            // "All Microphones" follows the change on every device, so none is left live while the
            // state says muted (or the other way round).
            Log.Debug(Source, $"External change on one of {FullName}: applying it to all");
            _target.SetMuted(muted);
        }

        StateChanged?.Invoke(this, new MicStateChange(State, false, false));
    });

    private void OnDevicesChanged() => _dispatcher.Post(() =>
    {
        if (!_enabled)
        {
            return;
        }

        var muted = _target.GetMuted();
        var state = muted is null ? MicState.Unavailable : muted.Value ? MicState.Muted : MicState.Online;
        if (state == State)
        {
            return;
        }

        // A device came back: reapply what the user wants instead of adopting the device's state.
        if (State != MicState.Unavailable && muted is not null && Options.ForceState)
        {
            _target.SetMuted(State == MicState.Muted);
            return;
        }
        State = state;
        StateChanged?.Invoke(this, new MicStateChange(State, false, false));
    });

    public void Dispose()
    {
        Disable();
        _target.Changed -= OnTargetChanged;
        _target.DevicesChanged -= OnDevicesChanged;
        _target.Dispose();
    }
}