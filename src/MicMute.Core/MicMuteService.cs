using MicMute.Core.Actions;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using MicMute.Core.Runtime;
using MicMute.Core.Microphones;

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
    private ILevelMeter? _meter;
    private int _lastLevel;
    private bool _activity;
    private ProfileConfig? _linkedProfile;
    private string? _lastElevatedApp;
    private bool _pausedByUser;
    private bool _pausedByApp;
    private bool _started;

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

    // ------------------------------------------------------------------ Lifecycle

    public void Start(string? profileName = null)
    {
        _started = true;
        if (_platform.Tray is { } tray)
        {
            tray.ItemInvoked += (id, alternate) => _dispatcher.Post(() => OnTrayItem(id, alternate));
            tray.Activated += () => _dispatcher.Post(OnTrayActivated);
        }
        if (_platform.Windows is { } windows)
            windows.ForegroundChanged += app => _dispatcher.Post(() => OnForegroundChanged(app));
        if (_platform.Overlay is { } overlay)
            overlay.PositionsChanged += () => _dispatcher.Post(() => ConfigChanged?.Invoke());
        if (_platform.Theme is { } theme)
            theme.Changed += () => _dispatcher.Post(UpdateTray);

        _platform.Input.Start(_engine);
        RegisterGlobalHotkeys();
        _globalResources.Add(_dispatcher.Every(TimeSpan.FromSeconds(3), CheckLinkedApps));

        SwitchProfile(profileName ?? Config.DefaultProfile, showOsd: false);
    }

    /// <summary>Applies a new config (settings saved or config.json edited externally), keeping the active profile.</summary>
    public void ApplyConfig(AppConfig config)
    {
        var current = ActiveProfile?.Name;
        Config = config;
        RegisterGlobalHotkeys();
        _linkedProfile = null;
        SwitchProfile(current is not null && config.FindProfile(current) is not null ? current : config.DefaultProfile, showOsd: false);
    }

    public void SwitchProfile(string? name, bool showOsd = true)
    {
        var profile = Config.FindProfile(name) ?? Config.GetDefaultProfile();
        if (name is not null && profile.Name != name)
            Log.Warn(Source, $"Profile '{name}' not found; using '{profile.Name}'");

        TearDownProfile(unmute: true);
        ActiveProfile = profile;
        Log.Info(Source, $"Switching to profile '{profile.Name}'");

        CreateControllers(profile);
        RegisterHotkeys();

        foreach (var controller in _controllers)
            controller.Enable(Config.MuteOnStartup);

        if (profile.Sound.Enabled)
            _platform.Sound?.Prepare(profile.Sound.Device);

        SetupOverlay(profile);

        if (profile.AfkTimeoutMs > 0 && _controllers.Any(c => !c.IsPushMode))
            _profileResources.Add(_dispatcher.Every(TimeSpan.FromSeconds(1), CheckIdle));

        UpdatePauseForApp(_platform.Windows?.GetForegroundApp());
        UpdateTray();

        if (showOsd && Config.SwitchProfileOsd)
            ShowOsd($"Profile: {profile.Name}", OsdAccent.Info, null);

        // Initial run so lighting/actions reflect the current state (v1: onUpdateState on switch).
        if (_controllers.Count > 0)
            RunActions(_controllers[0], hotkeyTriggered: false);

        StatusChanged?.Invoke();
    }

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
                PttDelayMs = profile.PttDelayMs,
                ForceState = Config.ForceMicrophoneState || micConfig.Device.Kind == DeviceKind.All,
                VolumeLock = profile.VolumeLock,
            };
            var controller = new MicrophoneController(micConfig, target, options, _dispatcher);
            controller.StateChanged += OnControllerStateChanged;

            // "All Microphones" replaces every other microphone in the profile (v1).
            if (micConfig.Device.Kind == DeviceKind.All)
            {
                foreach (var other in _controllers)
                    other.Dispose();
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
                return provider.Create(selector);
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
                Register(controller, controller.Config.UnmuteHotkey, HotkeyRole.Unmute);
        }

        // v1: when one hotkey controls several microphones, their state is forced so they stay in sync.
        foreach (var (controller, shared) in _sharedHotkey)
        {
            if (shared)
                controller.Options.ForceState = true;
        }

        void Register(MicrophoneController controller, HotkeyDefinition? hotkey, HotkeyRole role)
        {
            if (hotkey is null || hotkey.IsEmpty)
                return;
            if (_platform.Input.ExplainUnsupported(hotkey) is { } reason)
                Log.Warn(Source, $"{hotkey}: {reason}");

            var isFirst = _engine.CountRegistrations(hotkey) == 0;
            if (!isFirst)
            {
                _sharedHotkey[controller] = true;
                foreach (var other in _controllers.Where(c => Equals(c.Config.MuteHotkey, hotkey) || Equals(c.Config.UnmuteHotkey, hotkey)))
                    _sharedHotkey[other] = true;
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
            registration.Dispose();
        _globalHotkeys.Clear();

        if (Config.Hotkeys.OverlayToggle is { IsEmpty: false } toggle)
            _globalHotkeys.Add(_engine.Register(toggle, (kind, _) => { if (kind == HotkeyEventKind.Pressed) OverlayCommand("toggle"); }));
        if (Config.Hotkeys.OverlayLock is { IsEmpty: false } lockKey)
            _globalHotkeys.Add(_engine.Register(lockKey, (kind, _) => { if (kind == HotkeyEventKind.Pressed) OverlayCommand("lock"); }));
    }

    private void TearDownProfile(bool unmute)
    {
        foreach (var resource in _profileResources)
            resource.Dispose();
        _profileResources.Clear();

        _meter?.Dispose();
        _meter = null;
        _platform.Overlay?.Hide();

        foreach (var controller in _controllers)
        {
            controller.StateChanged -= OnControllerStateChanged;
            controller.Disable();
            if (unmute && controller.State == MicState.Muted)
                controller.Target.SetMuted(false); // v1: switching profiles / exiting unmutes
            controller.Dispose();
        }
        _controllers.Clear();
    }

    /// <summary>Unmutes and releases everything (v1 exitMicMute).</summary>
    public void Shutdown()
    {
        if (!_started)
            return;
        _started = false;
        Log.Info(Source, "Exiting MicMute");
        _platform.Input.Stop();
        TearDownProfile(unmute: true);
        foreach (var resource in _globalResources.Concat(_globalHotkeys))
            resource.Dispose();
        _globalResources.Clear();
        _globalHotkeys.Clear();
    }

    public void Dispose()
    {
        Shutdown();
        _actions.Dispose();
    }

    // ------------------------------------------------------------------ State changes and feedback

    private void OnControllerStateChanged(MicrophoneController controller, MicStateChange change)
    {
        if (_controllers.Count == 1)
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
                var kind = controller.IsPushMode
                    ? (change.State == MicState.Muted ? SoundKind.PttOff : SoundKind.PttOn)
                    : (change.State == MicState.Muted ? SoundKind.Mute : SoundKind.Unmute);
                _platform.Sound?.Play(kind, profile.Sound.UseCustomSounds ? FindCustomSound(kind) : null, profile.Sound.Device, profile.Sound.Volume);
            }

            if (profile.Osd.Enabled)
            {
                // Several microphones with their own hotkeys: name the microphone (v1 getStateString).
                var specific = _controllers.Count > 1 && !_sharedHotkey.GetValueOrDefault(controller);
                var text = specific ? controller.StateText : $"Microphone {MicrophoneController.StateWord(change.State)}";
                ShowOsd(text, change.State == MicState.Muted ? OsdAccent.Muted : OsdAccent.Unmuted, change.State);
            }
        }

        RunActions(controller, change.HotkeyTriggered);
        StatusChanged?.Invoke();
    }

    private void RunActions(MicrophoneController controller, bool hotkeyTriggered)
    {
        if (ActiveProfile is not { Actions.Count: > 0 } profile || controller.State == MicState.Unavailable)
            return;
        _actions.Run(profile.Actions, new ActionContext(controller.ShortName, controller.FullName, controller.State, hotkeyTriggered));
    }

    private void ShowOsd(string text, OsdAccent accent, MicState? state)
    {
        if (_platform.Osd is not { } osd || ActiveProfile is not { } profile)
            return;
        if (profile.Osd.ExcludeFullscreen && _platform.Windows?.IsForegroundFullscreen() == true)
            return;
        osd.Show(new OsdRequest(text, accent, state, profile.Osd, IsDarkTheme));
    }

    public bool IsDarkTheme => Config.Theme switch
    {
        ThemePreference.Dark => true,
        ThemePreference.Light => false,
        _ => _platform.Theme?.IsDark ?? true,
    };

    /// <summary>Custom sounds: mute|unmute|ptt_on|ptt_off.{wav,mp3,ogg,flac} in the config/exe folders (v1).</summary>
    public Func<SoundKind, string?> FindCustomSound { get; set; } = _ => null;

    /// <summary>Custom overlay icons: overlay_mute|overlay_unmute.{ico,png,jpg}.</summary>
    public Func<bool, string?> FindCustomOverlayIcon { get; set; } = _ => null;

    private void SetupOverlay(ProfileConfig profile)
    {
        if (_platform.Overlay is not { IsSupported: true } overlay || !profile.Overlay.Enabled || _controllers.Count != 1)
            return;

        var controller = _controllers[0];
        overlay.Show(profile.Overlay, controller.State,
            profile.Overlay.UseCustomIcons ? FindCustomOverlayIcon(true) : null,
            profile.Overlay.UseCustomIcons ? FindCustomOverlayIcon(false) : null);

        if (!profile.Overlay.ActivityIndicator.Enabled)
            return;

        _meter = controller.Target.CreateLevelMeter();
        if (_meter is null)
            return;
        var threshold = profile.Overlay.ActivityIndicator.Threshold;
        _meter.LevelChanged += level =>
        {
            // v1: active when above the threshold or when the level jumps by 3+ (speech onset).
            var active = level >= threshold || Math.Abs(level - _lastLevel) >= 3;
            _lastLevel = level;
            if (active != _activity)
                _dispatcher.Post(() =>
                {
                    if (active == _activity)
                        return;
                    _activity = active && controller.State == MicState.Online;
                    overlay.SetActivity(_activity);
                });
        };
    }

    // ------------------------------------------------------------------ Tray

    private void UpdateTray()
    {
        if (_platform.Tray is not { IsAvailable: true } tray)
            return;

        var single = _controllers.Count == 1 ? _controllers[0] : null;
        var canToggle = single is not null && (!single.IsPushMode || single.IsHybrid);
        var state = single?.State;
        var tooltip = single is null
            ? "MicMute"
            : $"Microphone {MicrophoneController.StateWord(single.State)}";
        tray.Update(new TrayState(state, tooltip, BuildTrayMenu(canToggle), ClickToggles: canToggle));
    }

    private List<TrayMenuItem> BuildTrayMenu(bool canToggle)
    {
        var items = new List<TrayMenuItem>
        {
            new() { Id = "toggle", Text = "Toggle microphone", Enabled = canToggle, IsDefault = canToggle },
            new()
            {
                Id = "profiles", Text = "Profile",
                Children = Config.Profiles.Select(p => new TrayMenuItem
                {
                    Id = "profile:" + p.Name, Text = p.Name, Radio = true, Checked = p == ActiveProfile,
                }).ToList(),
            },
        };

        if (ActiveProfile?.Actions.Any(a => a is AuraSyncActionConfig or OpenRgbActionConfig) == true
            && _platform.Lighting.FirstOrDefault(l => l.IsAvailable) is { } lighting)
        {
            items.Add(new TrayMenuItem
            {
                Id = "lighting", Text = lighting.Kind == "AuraSync" ? "Aura Sync" : "RGB lighting",
                Children =
                [
                    new() { Id = "lighting:pause", Text = "Pause", Checked = lighting.IsPaused },
                    new() { Id = "lighting:reset", Text = "Reset" },
                ],
            });
        }

        items.Add(new TrayMenuItem
        {
            Id = "settings", Text = "Settings…",
            Alternate = new TrayMenuItem { Id = "config-file", Text = "Open config file" },
        });
        items.Add(TrayMenuItem.Separator());
        items.Add(new TrayMenuItem { Id = "pause-hotkeys", Text = "Pause hotkeys", Checked = HotkeysPaused });
        if (_platform.Autostart is { } autostart)
            items.Add(new TrayMenuItem { Id = "startup", Text = "Start on boot", Checked = autostart.IsEnabled });
        if (DebugMode)
        {
            items.Add(new TrayMenuItem
            {
                Id = "debug", Text = "Debug",
                Children = [new() { Id = "logs", Text = "View log" }, new() { Id = "list-hotkeys", Text = "Log hotkeys" }],
            });
        }
        items.Add(new TrayMenuItem { Id = "updates", Text = "Check for updates" });
        items.Add(new TrayMenuItem { Id = "help", Text = "Help", Alternate = new TrayMenuItem { Id = "logs", Text = "Show logs" } });
        items.Add(new TrayMenuItem { Id = "about", Text = "About" });
        items.Add(new TrayMenuItem { Id = "reload", Text = "Reload" });
        items.Add(new TrayMenuItem { Id = "exit", Text = "Exit" });
        return items;
    }

    private void OnTrayActivated()
    {
        if (_controllers.Count == 1 && (!_controllers[0].IsPushMode || _controllers[0].IsHybrid))
            _controllers[0].Toggle();
    }

    private void OnTrayItem(string id, bool alternate)
    {
        switch (id)
        {
            case "toggle":
                OnTrayActivated();
                break;
            case "settings" when !alternate:
                Shell?.ShowSettings();
                break;
            case "settings":
            case "config-file":
                Shell?.OpenConfigFile();
                break;
            case "pause-hotkeys":
                SetHotkeysPaused(!_pausedByUser);
                break;
            case "startup":
                if (_platform.Autostart is { } autostart)
                {
                    var error = autostart.SetEnabled(!autostart.IsEnabled, autostart.IsElevated, "--background");
                    if (error is not null)
                        _platform.Notifications?.Notify("MicMute", $"Couldn't change start on boot: {error}");
                }
                UpdateTray();
                break;
            case "lighting:pause":
                foreach (var light in _platform.Lighting)
                    light.IsPaused = !light.IsPaused;
                if (_platform.Lighting.All(l => !l.IsPaused) && _controllers.Count > 0)
                    RunActions(_controllers[0], hotkeyTriggered: false);
                UpdateTray();
                break;
            case "lighting:reset":
                foreach (var light in _platform.Lighting)
                    light.Reset();
                break;
            case "list-hotkeys":
                foreach (var c in _controllers)
                    Log.Info(Source, $"{c.FullName}: {c.Config.Mode} {c.Config.MuteHotkey} {c.Config.UnmuteHotkey}");
                break;
            case "logs":
                Shell?.ShowLogs();
                break;
            case "help" when alternate:
                Shell?.ShowLogs();
                break;
            case "help":
                Shell?.OpenHelp();
                break;
            case "updates":
                Shell?.ShowAbout(checkForUpdates: true);
                break;
            case "about":
                Shell?.ShowAbout();
                break;
            case "reload":
                ApplyConfig(Config);
                break;
            case "exit":
                Shell?.Exit();
                break;
            default:
                if (id.StartsWith("profile:", StringComparison.Ordinal))
                {
                    _linkedProfile = null;
                    SwitchProfile(id["profile:".Length..]);
                }
                break;
        }
    }

    public void SetHotkeysPaused(bool paused)
    {
        _pausedByUser = paused;
        _engine.Paused = HotkeysPaused;
        Log.Info(Source, paused ? "Hotkeys paused" : "Hotkeys resumed");
        UpdateTray();
        StatusChanged?.Invoke();
    }

    // ------------------------------------------------------------------ Automation

    private void OnForegroundChanged(AppInfo? app)
    {
        if (app is null || ActiveProfile is not { } profile)
            return;

        if (app.IsElevated && Config.NotifyForAdminApps && !IsElevated && app.ProcessName != _lastElevatedApp)
        {
            _lastElevatedApp = app.ProcessName;
            Log.Info(Source, $"Detected elevated app: {app.ProcessName} ({app.ProcessId})");
            _platform.Notifications?.Notify("MicMute",
                "An app running as administrator is in the foreground. Start MicMute as administrator for hotkeys to work in it (Settings ▸ Start on boot ▸ As administrator).");
        }

        if (profile.AutoExitApps.FirstOrDefault(app.Matches) is { } exitApp)
        {
            Log.Info(Source, $"Detected auto-exit app: {app.ProcessName} ({app.ProcessId}) matching '{exitApp}'");
            Shell?.Exit(0);
            return;
        }

        UpdatePauseForApp(app);
        CheckLinkedApps();
    }

    private void UpdatePauseForApp(AppInfo? app)
    {
        var paused = app is not null && ActiveProfile?.PauseHotkeysApps.Any(app.Matches) == true;
        if (paused == _pausedByApp)
            return;
        _pausedByApp = paused;
        _engine.Paused = HotkeysPaused;
        Log.Info(Source, paused ? $"Hotkeys paused while {app!.ProcessName} is focused" : "Hotkeys resumed");
        StatusChanged?.Invoke();
    }

    private void CheckLinkedApps()
    {
        if (_platform.Windows is not { } windows)
            return;

        if (_linkedProfile is { } linked)
        {
            if (!IsAnyRunning(windows, linked))
            {
                Log.Info(Source, $"Linked app closed: {string.Join(", ", linked.LinkedApps)}");
                _linkedProfile = null;
                SwitchProfile(Config.DefaultProfile);
            }
            return;
        }

        foreach (var profile in Config.Profiles.Where(p => p.LinkedApps.Count > 0))
        {
            if (IsAnyRunning(windows, profile))
            {
                Log.Info(Source, $"Detected linked app for profile '{profile.Name}'");
                _linkedProfile = profile;
                if (ActiveProfile != profile)
                    SwitchProfile(profile.Name);
                return;
            }
        }
    }

    private static bool IsAnyRunning(IWindowTracker windows, ProfileConfig profile)
    {
        var apps = windows.GetRunningApps(includeBackground: !profile.LinkedAppsForegroundOnly);
        return apps.Any(app => profile.LinkedApps.Any(app.Matches));
    }

    private bool _wasIdle;

    private void CheckIdle()
    {
        if (ActiveProfile is not { AfkTimeoutMs: > 0 } profile || _platform.Idle?.GetIdleTime() is not { } idle)
            return;

        if (idle.TotalMilliseconds < profile.AfkTimeoutMs)
        {
            if (_wasIdle)
                Log.Info(Source, "Idling ended");
            _wasIdle = false;
            return;
        }

        if (!_wasIdle)
            Log.Info(Source, $"Detected idling for {idle.TotalSeconds:0} s");
        _wasIdle = true;
        foreach (var controller in _controllers.Where(c => !c.IsPushMode))
            controller.SetMuted(true);
    }

    // ------------------------------------------------------------------ Status

    public StatusSnapshot GetStatus()
    {
        var mics = _controllers.Select((c, i) => new MicrophoneStatus
        {
            Index = i + 1,
            Name = c.ShortName,
            FullName = c.FullName,
            State = StateName(c.State),
            Mode = c.Config.Mode.ToString(),
            Device = c.Config.Device.DisplayName,
        }).ToList();

        return new StatusSnapshot
        {
            Profile = ActiveProfile?.Name ?? string.Empty,
            DefaultProfile = Config.DefaultProfile,
            Profiles = Config.Profiles.Select(p => p.Name).ToList(),
            Microphones = mics,
            State = AggregateState(_controllers.Select(c => c.State).ToList()),
            HotkeysPaused = HotkeysPaused,
            HotkeyBackend = _platform.Input.Name,
        };
    }

    public static string StateName(MicState state) => state switch
    {
        MicState.Muted => "muted",
        MicState.Online => "unmuted",
        _ => "unavailable",
    };

    public static string AggregateState(IReadOnlyList<MicState> states)
    {
        if (states.Count == 0 || states.All(s => s == MicState.Unavailable))
            return "unavailable";
        return states.Any(s => s == MicState.Online) ? "unmuted" : "muted";
    }
}
