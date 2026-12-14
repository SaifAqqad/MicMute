using MicMute.Core.Actions;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Runtime;

namespace MicMute.Core;

/// <summary>Reacting to microphone state changes: tray, overlay, sound, OSD and actions.</summary>
public sealed partial class MicMuteService
{
    private void OnControllerStateChanged(MicrophoneController controller, MicStateChange change)
    {
        if (change.State == MicState.Online)
        {
            _lastSoundMs = _dispatcher.NowMs; // unmuting counts as being there, or silence would mute again at once
        }

        // Only while it's up: an overlay that was turned off (or left behind by a profile without
        // one) would show itself again to report the new state.
        if (_controllers.Count == 1 && _overlayActive)
        {
            _platform.Overlay?.SetState(change.State);
            if (change.State == MicState.Muted && _activity)
            {
                _activity = false;
                _platform.Overlay?.SetActivity(false);
            }
        }
        UpdateTray();

        if (change.ShowFeedback && ActiveProfile is { } profile)
        {
            if (profile.Sound.Enabled && change.State != MicState.Unavailable)
            {
                var pttSounds = profile.Sound.Style switch
                {
                    SoundStyle.MuteUnmute => false,
                    SoundStyle.PushToTalk => true,
                    _ => controller.ActingBinding.IsPushMode,
                };
                var kind = pttSounds
                    ? (change.State == MicState.Muted ? SoundKind.PttOff : SoundKind.PttOn)
                    : (change.State == MicState.Muted ? SoundKind.Mute : SoundKind.Unmute);
                _platform.Sound?.Play(kind, profile.Sound.UseCustomSounds ? FindCustomSound(kind) : null, profile.Sound.Device, profile.Sound.Volume);
            }

            if (profile.Osd.Enabled)
            {
                // Several microphones with their own hotkeys: name the microphone (v1 getStateString).
                var specific = _controllers.Count > 1 && !_sharedHotkey.GetValueOrDefault(controller);
                var text = specific ? controller.StateText : MicrophoneController.MicrophoneStateText(change.State);
                ShowOsd(text, change.State == MicState.Muted ? OsdAccent.Muted : OsdAccent.Unmuted, change.State);
            }
        }

        if (!_applyingProfile)
        {
            RunActions(controller, change.HotkeyTriggered);
            StatusChanged?.Invoke();
        }
    }

    private void RunActions(MicrophoneController controller, bool hotkeyTriggered)
    {
        // Runs for a profile without actions too, so lighting from the previous profile is let go.
        if (ActiveProfile is not { } profile || controller.State == MicState.Unavailable)
        {
            return;
        }

        _actions.Run(profile.Actions, new ActionContext(controller.ShortName, controller.FullName, controller.State, hotkeyTriggered));
    }

    private void ShowOsd(string text, OsdAccent accent, MicState? state)
    {
        if (_platform.Osd is not { } osd || ActiveProfile is not { } profile)
        {
            return;
        }

        if (profile.Osd.ExcludeFullscreen && _platform.Windows?.IsForegroundFullscreen() == true)
        {
            return;
        }

        osd.Show(new OsdRequest(text, accent, state, profile.Osd, IsDarkTheme));
    }

    public bool IsDarkTheme => Config.Theme switch
    {
        ThemePreference.Dark => true,
        ThemePreference.Light => false,
        _ => _platform.Theme?.IsDark ?? true,
    };

    /// <summary>
    /// How long the activity indicator stays on after the level drops below its threshold: speech
    /// has short gaps, and turning off at once makes it flicker. The settings' level bar uses it too.
    /// </summary>
    public const int ActivityHoldMs = 350;

    /// <summary>Custom sounds: mute|unmute|ptt_on|ptt_off.{wav,mp3,ogg,flac} in the config/exe folders (v1).</summary>
    public Func<SoundKind, string?> FindCustomSound { get; set; } = _ => null;

    /// <summary>Custom overlay icons: overlay_mute|overlay_unmute.{ico,png,jpg}.</summary>
    public Func<bool, string?> FindCustomOverlayIcon { get; set; } = _ => null;

    // Mirrors the overlay's own hidden/locked flags so the tray can show them as checkmarks.
    // Show() clears "hidden"; the lock survives profile switches, like in the overlay itself.
    private bool _overlayActive;
    private bool _overlayHidden;
    private bool _overlayUnlocked;

    private void ShowOverlay(IOverlayService overlay, OverlayConfig config, MicState state)
    {
        overlay.Show(config, state,
            config.UseCustomIcons ? FindCustomOverlayIcon(true) : null,
            config.UseCustomIcons ? FindCustomOverlayIcon(false) : null);
        _overlayActive = true;
        _overlayHidden = false;
    }

    private void SetOverlayHidden(bool hidden)
    {
        if (_platform.Overlay is not { } overlay || !_overlayActive || hidden == _overlayHidden)
        {
            return;
        }

        overlay.ToggleVisible();
        _overlayHidden = hidden;
        UpdateTray();
    }

    private void SetOverlayUnlocked(bool unlocked)
    {
        if (_platform.Overlay is not { } overlay || !_overlayActive || unlocked == _overlayUnlocked)
        {
            return;
        }

        overlay.ToggleLock();
        _overlayUnlocked = unlocked;
        _overlayHidden = false; // toggling the lock always shows the overlay
        UpdateTray();
    }

    /// <summary>The controller's level meter, shared by the activity dot and the idle mute; null if it has none.</summary>
    private ILevelMeter? LevelMeterFor(MicrophoneController controller)
    {
        if (!_meters.TryGetValue(controller, out var meter))
        {
            meter = controller.Target.CreateLevelMeter();
            _meters[controller] = meter;
        }

        return meter;
    }

    /// <summary>
    /// Reports the loudest level (0-100) of these microphones until disposed, on the meters' threads:
    /// the scale the idle mute and the activity dot compare their thresholds with. For the settings,
    /// which show it next to those thresholds, so it uses its own meters on any profile's devices.
    /// </summary>
    public IDisposable WatchLevel(IReadOnlyList<DeviceSelector> devices, Action<int> onLevel)
    {
        var targets = new List<IMicrophoneTarget>();
        var meters = new List<ILevelMeter>();
        foreach (var device in devices.Distinct())
        {
            try
            {
                var target = CreateTarget(device);
                targets.Add(target);
                if (target.CreateLevelMeter() is { } meter)
                {
                    meters.Add(meter);
                }
            }
            catch (Exception ex)
            {
                Log.Debug(Source, $"Can't read the level of '{device.DisplayName}': {ex.Message}");
            }
        }

        var combined = new CombinedLevelMeter(meters);
        combined.LevelChanged += onLevel;
        return new DisposableAction(() =>
        {
            combined.LevelChanged -= onLevel;
            combined.Dispose();
            foreach (var target in targets)
            {
                target.Dispose();
            }
        });
    }

    private void SetupOverlay(ProfileConfig profile)
    {
        if (_platform.Overlay is not { IsSupported: true } overlay || !profile.Overlay.Enabled || _controllers.Count != 1)
        {
            return;
        }

        var controller = _controllers[0];
        ShowOverlay(overlay, profile.Overlay, controller.State);

        if (!profile.Overlay.ActivityIndicator.Enabled)
        {
            return;
        }

        if (LevelMeterFor(controller) is not { } meter)
        {
            return;
        }

        var threshold = profile.Overlay.ActivityIndicator.Threshold;
        long lastActiveMs = 0;
        meter.LevelChanged += level =>
        {
            // Only the threshold counts, so the level bar under its slider shows what lights the dot.
            // (v1 also lit it when the level jumped by 3, which almost any noise does.)
            var now = Environment.TickCount64;
            var active = level >= threshold;
            if (active)
            {
                lastActiveMs = now;
            }
            else if (now - lastActiveMs < ActivityHoldMs)
            {
                active = true;
            }

            if (active != _activity)
            {
                _dispatcher.Post(() =>
                {
                    if (active == _activity)
                    {
                        return;
                    }

                    _activity = active && controller.State == MicState.Online;
                    overlay.SetActivity(_activity);
                });
            }
        };
    }
}