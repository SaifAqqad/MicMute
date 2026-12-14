using MicMute.Core.Actions;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Microphones;
using MicMute.Core.Platform;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Runtime;
using RentADeveloper.ResXLocalization;

namespace MicMute.Core;

/// <summary>
/// The MicMute runtime: owns the active profile's microphone controllers and wires hotkeys,
/// feedback (sound, OSD, overlay, tray), actions, linked apps, auto-exit and AFK together.
/// Everything runs on the core <see cref="IDispatcher"/>.
/// </summary>
public sealed partial class MicMuteService : IDisposable
{
    private const string Source = "Main";

    private readonly PlatformServices _platform;
    private readonly IDispatcher _dispatcher;
    private readonly HotkeyEngine _engine;
    private readonly ActionRunner _actions;
    private readonly List<MicrophoneController> _controllers = [];
    private readonly List<IDisposable> _profileResources = [];
    private readonly List<IDisposable> _globalResources = [];
    private readonly Dictionary<MicrophoneController, bool> _sharedHotkey = [];
    private readonly Dictionary<MicrophoneController, ILevelMeter?> _meters = [];
    private bool _activity;
    private ProfileConfig? _linkedProfile;
    private string? _lastElevatedApp;
    private bool _pausedByUser;
    private bool _pausedByApp;
    private bool _started;

    // Set while controllers are enabled during a profile switch: ApplyProfile runs the actions
    // once afterwards, instead of once per controller's initial state report as well.
    private bool _applyingProfile;

    public MicMuteService(PlatformServices platform, IDispatcher dispatcher, HotkeyEngine engine, AppConfig config)
    {
        _platform = platform;
        _dispatcher = dispatcher;
        _engine = engine;
        Config = config;
        _actions = new ActionRunner(platform.Processes, kind => platform.Lighting.FirstOrDefault(l => l.Kind == kind));
    }

    public AppConfig Config { get; private set; }

    public ProfileConfig? ActiveProfile { get; private set; }

    public IReadOnlyList<MicrophoneController> Controllers => _controllers;

    public IAppShell? Shell { get; set; }

    public bool DebugMode { get; set; }

    /// <summary>True when MicMute itself runs elevated (Windows) — suppresses the admin-app notice.</summary>
    public bool IsElevated { get; set; }

    public bool HotkeysPaused => _pausedByUser || _pausedByApp;

    /// <summary>Raised on the core thread after any state change (mic state, profile, pause).</summary>
    public event Action? StatusChanged;

    /// <summary>Raised when the config object was changed by the service and should be saved.</summary>
    public event Action? ConfigChanged;


    public void Start(string? profileName = null)
    {
        _started = true;
        if (_platform.Tray is { } tray)
        {
            tray.ItemInvoked += (id, alternate) => _dispatcher.Post(() => OnTrayItem(id, alternate));
            tray.Activated += () => _dispatcher.Post(OnTrayActivated);
        }
        if (_platform.Windows is { } windows)
        {
            windows.ForegroundChanged += app => _dispatcher.Post(() => OnForegroundChanged(app));
        }

        if (_platform.Overlay is { } overlay)
        {
            overlay.PositionsChanged += () => _dispatcher.Post(() => ConfigChanged?.Invoke());
        }

        if (_platform.Theme is { } theme)
        {
            theme.Changed += () => _dispatcher.Post(UpdateTray);
        }

        _platform.Input.Start(_engine);
        _engine.RawInput += OnRawInput;
        if (_platform.Gamepads is { } gamepads)
        {
            gamepads.DevicesChanged += () => _dispatcher.Post(OnGamepadsChanged);
        }

        UpdateGamepads();
        RegisterGlobalHotkeys();
        _globalResources.Add(_dispatcher.Every(TimeSpan.FromSeconds(3), CheckLinkedApps));

        SwitchProfile(profileName ?? Config.DefaultProfile, showOsd: false);
    }

    /// <summary>Applies a new config (settings saved or config.json edited externally), keeping the active profile.</summary>
    public void ApplyConfig(AppConfig config)
    {
        var current = ActiveProfile;
        var updated = current is null ? null : FindUpdatedProfile(Config, config, current);
        Config = config;
        UpdateGamepads();
        RegisterGlobalHotkeys();
        _linkedProfile = null;
        if (current is not null && updated is not null)
        {
            // Same profile, new settings: saving a setting must not mute, unmute or rerun actions.
            ApplyProfile(updated, showOsd: false, keepState: true, previousActions: ActionsKey(current));
        }
        else
        {
            SwitchProfile(config.DefaultProfile, showOsd: false);
        }
    }

    public void SwitchProfile(string? name, bool showOsd = true)
    {
        var profile = Config.FindProfile(name) ?? Config.GetDefaultProfile();
        if (name is not null && profile.Name != name)
        {
            Log.Warn(Source, $"Profile '{name}' not found; using '{profile.Name}'");
        }

        Log.Info(Source, $"Switching to profile '{profile.Name}'");
        ApplyProfile(profile, showOsd, keepState: false, previousActions: null);
    }

    /// <summary>The active profile in a new config: same name, or renamed in place (same position, new name).</summary>
    private static ProfileConfig? FindUpdatedProfile(AppConfig old, AppConfig updated, ProfileConfig active)
    {
        if (updated.FindProfile(active.Name) is { } sameName)
        {
            return sameName;
        }

        var index = old.Profiles.FindIndex(p => p.Name == active.Name);
        return index >= 0 && index < updated.Profiles.Count && old.FindProfile(updated.Profiles[index].Name) is null
            ? updated.Profiles[index]
            : null;
    }

    private static string ActionsKey(ProfileConfig profile) =>
        ConfigStore.Serialize(new AppConfig { Profiles = [new ProfileConfig { Actions = profile.Actions }] });

    /// <summary>
    /// Builds the profile's controllers. <paramref name="keepState"/> (settings re-applied to the
    /// active profile) keeps each microphone as it is instead of unmuting the old ones and applying
    /// "start muted", and only reruns actions that changed.
    /// </summary>
    private void ApplyProfile(ProfileConfig profile, bool showOsd, bool keepState, string? previousActions)
    {
        var overlayWasHidden = keepState && _overlayActive && _overlayHidden;
        var before = keepState ? _controllers.Select(c => c.Config).ToList() : [];

        // A microphone that's no longer in the profile is unmuted like on a profile switch (v1).
        TearDownProfile(controller => !keepState || !profile.Microphones.Any(m => Equals(m.Device, controller.Config.Device)));
        ActiveProfile = profile;

        CreateControllers(profile);
        RegisterHotkeys();

        _applyingProfile = true;
        try
        {
            foreach (var controller in _controllers)
            {
                controller.Enable(!keepState && Config.MuteOnStartup, keepState && before.Any(old => WorksTheSame(old, controller.Config)));
            }
        }
        finally
        {
            _applyingProfile = false;
        }

        if (profile.Sound.Enabled)
        {
            _platform.Sound?.Prepare(profile.Sound.Device);
        }

        SetupOverlay(profile);
        if (overlayWasHidden)
        {
            SetOverlayHidden(true); // hidden from the tray or a hotkey: a settings save doesn't show it again
        }

        SetupIdle(profile);

        UpdatePauseForApp(_platform.Windows?.GetForegroundApp());
        UpdateTray();

        if (showOsd && Config.SwitchProfileOsd)
        {
            ShowOsd(Localizer.Current.Get(StringsKeys.status_profile, MessageArguments.FromValues(profile.Name)), OsdAccent.Info, null);
        }

        // Initial run so lighting/actions reflect the current state (v1: onUpdateState on switch).
        if (_controllers.Count > 0 && (previousActions is null || previousActions != ActionsKey(profile)))
        {
            RunActions(_controllers[0], hotkeyTriggered: false);
        }

        StatusChanged?.Invoke();
    }

    /// <summary>
    /// The save didn't change how this microphone's hotkey behaves. When it did (e.g. an Auto
    /// microphone got its first hotkey), the microphone starts over in its idle state.
    /// </summary>
    private static bool WorksTheSame(MicrophoneConfig old, MicrophoneConfig updated) =>
        Equals(old.Device, updated.Device) && old.Mode == updated.Mode && old.HoldAction == updated.HoldAction && old.HasHotkeys == updated.HasHotkeys;

    private void CreateControllers(ProfileConfig profile)
    {
        foreach (var micConfig in profile.Microphones)
        {
            IMicrophoneTarget target;
            try
            {
                target = CreateTarget(micConfig.Device);
            }
            catch (Exception ex)
            {
                Log.Error(Source, $"Can't use microphone '{micConfig.Device.DisplayName}'", ex);
                continue;
            }

            var options = new ControllerOptions
            {
                ReleaseDelayMs = micConfig.ReleaseDelayMs,
                ForceState = Config.ForceMicrophoneState,
                VolumeLock = profile.VolumeLock,
            };
            var controller = new MicrophoneController(micConfig, target, options, _dispatcher);
            controller.StateChanged += OnControllerStateChanged;

            // "All Microphones" replaces every other microphone in the profile (v1).
            if (micConfig.Device.Kind == DeviceKind.All)
            {
                foreach (var other in _controllers)
                {
                    other.Dispose();
                }

                _controllers.Clear();
                _controllers.Add(controller);
                break;
            }
            _controllers.Add(controller);
        }
    }

    private IMicrophoneTarget CreateTarget(DeviceSelector selector)
    {
        foreach (var provider in _platform.TargetProviders)
        {
            if (provider.CanCreate(selector))
            {
                return provider.Create(selector);
            }
        }

        return selector.Kind switch
        {
            DeviceKind.All => new AllDevicesTarget(_platform.Audio, Config.Integrations.Voicemeeter.IncludeInAllMicrophones
                ? _platform.TargetProviders.SelectMany(p => p.CreateAllTargets())
                : null),
            DeviceKind.Voicemeeter => throw new InvalidOperationException("Voicemeeter integration is disabled or unavailable"),
            _ => new AudioDeviceTarget(_platform.Audio, selector),
        };
    }

    private void RegisterHotkeys()
    {
        _sharedHotkey.Clear();
        foreach (var controller in _controllers)
        {
            Register(controller, controller.Config.MuteHotkey, HotkeyRole.Mute);
            if (controller.Config.Mode == HotkeyMode.Separate)
            {
                Register(controller, controller.Config.UnmuteHotkey, HotkeyRole.Unmute);
            }
        }

        // v1: when one hotkey controls several microphones, their state is forced so they stay in sync.
        foreach (var (controller, shared) in _sharedHotkey)
        {
            if (shared)
            {
                controller.Options.ForceState = true;
            }
        }

        void Register(MicrophoneController controller, HotkeyDefinition? hotkey, HotkeyRole role)
        {
            if (hotkey is null || hotkey.IsEmpty)
            {
                return;
            }

            if (_platform.Input.ExplainUnsupported(hotkey) is { } reason)
            {
                Log.Warn(Source, $"{hotkey}: {reason}");
            }

            var isFirst = _engine.CountRegistrations(hotkey) == 0;
            if (!isFirst)
            {
                _sharedHotkey[controller] = true;
                foreach (var other in _controllers.Where(c => Equals(c.Config.MuteHotkey, hotkey) || Equals(c.Config.UnmuteHotkey, hotkey)))
                {
                    _sharedHotkey[other] = true;
                }
            }
            else
            {
                _sharedHotkey.TryAdd(controller, false);
            }

            var registration = _engine.Register(hotkey, (kind, ts) => controller.OnHotkey(role, kind, ts, feedback: isFirst));
            _profileResources.Add(registration);
        }
    }

    private readonly List<IDisposable> _globalHotkeys = [];

    private void RegisterGlobalHotkeys()
    {
        foreach (var registration in _globalHotkeys)
        {
            registration.Dispose();
        }

        _globalHotkeys.Clear();

        if (Config.Hotkeys.OverlayToggle is { IsEmpty: false } toggle)
        {
            _globalHotkeys.Add(_engine.Register(toggle, (kind, _) => { if (kind == HotkeyEventKind.Pressed) { OverlayCommand("toggle"); } }));
        }

        if (Config.Hotkeys.OverlayLock is { IsEmpty: false } lockKey)
        {
            _globalHotkeys.Add(_engine.Register(lockKey, (kind, _) => { if (kind == HotkeyEventKind.Pressed) { OverlayCommand(_overlayUnlocked ? "lock" : "unlock"); } }));
        }
    }

    private void TearDownProfile(Func<MicrophoneController, bool> unmute)
    {
        foreach (var resource in _profileResources)
        {
            resource.Dispose();
        }

        _profileResources.Clear();

        // Pending CLI push-to-talk releases belong to the old controllers.
        foreach (var timer in _commandPttTimers.Values)
        {
            timer.Dispose();
        }

        _commandPttTimers.Clear();

        foreach (var meter in _meters.Values)
        {
            meter?.Dispose();
        }

        _meters.Clear();
        _platform.Overlay?.Hide();
        _overlayActive = false;
        _countdown = null;

        foreach (var controller in _controllers)
        {
            controller.StateChanged -= OnControllerStateChanged;
            controller.Disable();
            if (controller.State == MicState.Muted && unmute(controller))
            {
                controller.Target.SetMuted(false); // v1: switching profiles / exiting unmutes
            }

            controller.Dispose();
        }
        _controllers.Clear();
    }

    /// <summary>Unmutes and releases everything (v1 exitMicMute).</summary>
    public void Shutdown()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        Log.Info(Source, "Exiting MicMute");
        _platform.Input.Stop();
        _platform.Gamepads?.Stop();
        TearDownProfile(_ => true);
        foreach (var resource in _globalResources.Concat(_globalHotkeys))
        {
            resource.Dispose();
        }

        _globalResources.Clear();
        _globalHotkeys.Clear();
    }

    public void Dispose()
    {
        Shutdown();
        _actions.Dispose();
    }
}