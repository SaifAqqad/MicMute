using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;

namespace MicMute.App.ViewModels;

public sealed record Choice<T>(T Value, string Label, string? Description = null)
{
    public override string ToString() => Label;
}

/// <summary>One microphone of a profile: device, hotkey mode and hotkeys.</summary>
public sealed partial class MicrophoneViewModel : ObservableObject
{
    private readonly ISettingsHost _host;
    private readonly Action _changed;

    public MicrophoneViewModel(ISettingsHost host, MicrophoneConfig config, IReadOnlyList<DeviceOption> devices, Action changed, Action<MicrophoneViewModel> remove)
    {
        _host = host;
        Config = config;
        _changed = changed;
        Remove = new RelayCommand(() => remove(this));
        Devices = new ObservableCollection<DeviceOption>(devices);
        if (!Devices.Any(d => d.Selector.Equals(config.Device)))
            Devices.Add(new DeviceOption(config.Device, config.Device.DisplayName + " (not connected)"));
        SelectedDevice = Devices.First(d => d.Selector.Equals(config.Device));
        Mode = Modes.First(m => m.Value == config.Mode);
        MuteHotkey = new HotkeyViewModel(host, MuteLabel, config.MuteHotkey, hk => { Config.MuteHotkey = hk; _changed(); });
        UnmuteHotkey = new HotkeyViewModel(host, "Unmute hotkey", config.UnmuteHotkey, hk => { Config.UnmuteHotkey = hk; _changed(); });
    }

    public MicrophoneConfig Config { get; }

    public IRelayCommand Remove { get; }

    public ObservableCollection<DeviceOption> Devices { get; }

    public static IReadOnlyList<Choice<HotkeyMode>> Modes { get; } =
    [
        new(HotkeyMode.Toggle, "Toggle", "One hotkey mutes and unmutes"),
        new(HotkeyMode.PushToTalk, "Push to talk", "Unmuted while the hotkey is held"),
        new(HotkeyMode.PushToMute, "Push to mute", "Muted while the hotkey is held"),
        new(HotkeyMode.Separate, "Separate", "Different hotkeys to mute and unmute"),
    ];

    [ObservableProperty]
    public partial DeviceOption SelectedDevice { get; set; }

    [ObservableProperty]
    public partial Choice<HotkeyMode> Mode { get; set; }

    public HotkeyViewModel MuteHotkey { get; }

    public HotkeyViewModel UnmuteHotkey { get; }

    public bool IsSeparate => Mode.Value == HotkeyMode.Separate;

    public bool IsPushMode => Mode.Value is HotkeyMode.PushToTalk or HotkeyMode.PushToMute;

    public string MuteLabel => Mode.Value switch
    {
        HotkeyMode.Separate => "Mute hotkey",
        HotkeyMode.PushToTalk => "Push-to-talk hotkey",
        HotkeyMode.PushToMute => "Push-to-mute hotkey",
        _ => "Toggle hotkey",
    };

    public bool Hybrid
    {
        get => Config.Hybrid;
        set
        {
            if (SetProperty(Config.Hybrid, value, Config, (c, v) => c.Hybrid = v))
                _changed();
        }
    }

    public string Title => SelectedDevice.DisplayName;

    partial void OnSelectedDeviceChanged(DeviceOption value)
    {
        if (value is null)
            return;
        Config.Device = value.Selector;
        OnPropertyChanged(nameof(Title));
        _changed();
    }

    partial void OnModeChanged(Choice<HotkeyMode> value)
    {
        if (value is null)
            return;
        Config.Mode = value.Value;
        if (value.Value != HotkeyMode.Separate)
            Config.UnmuteHotkey = null;
        if (MuteHotkey is not null)
            MuteHotkey.Label = MuteLabel;
        OnPropertyChanged(nameof(IsSeparate));
        OnPropertyChanged(nameof(IsPushMode));
        OnPropertyChanged(nameof(MuteLabel));
        _changed();
    }
}

/// <summary>A microphone action (Program / PowerShell / Shell / Aura Sync / OpenRGB).</summary>
public sealed partial class ActionViewModel(ActionConfig config, Action changed, Action<ActionViewModel> remove) : ObservableObject
{
    public ActionConfig Config { get; } = config;

    private IRelayCommand? _remove;

    public IRelayCommand Remove => _remove ??= new RelayCommand(() => remove(this));

    public string Kind => Config switch
    {
        ProgramActionConfig => "Program",
        PowershellActionConfig => "PowerShell",
        ShellActionConfig => "Shell script",
        AuraSyncActionConfig => "Aura Sync",
        OpenRgbActionConfig => "OpenRGB",
        _ => Config.Type,
    };

    public string Summary => Config switch
    {
        ProgramActionConfig p => string.IsNullOrWhiteSpace(p.Program) ? "No program selected" : Path.GetFileName(p.Program) + (p.Args.Length > 0 ? " " + p.Args : string.Empty),
        PowershellActionConfig ps => FirstLine(ps.Script),
        ShellActionConfig sh => $"{(string.IsNullOrEmpty(sh.Shell) ? "sh" : sh.Shell)}: {FirstLine(sh.Script)}",
        AuraSyncActionConfig a => $"Muted {a.MuteColor} · Unmuted {a.UnmuteColor}",
        OpenRgbActionConfig o => $"Muted {o.MuteColor} · Unmuted {o.UnmuteColor}",
        _ => string.Empty,
    };

    public bool IsProgram => Config is ProgramActionConfig;

    public bool IsScript => Config is PowershellActionConfig or ShellActionConfig;

    public bool IsLighting => Config is AuraSyncActionConfig or OpenRgbActionConfig;

    public bool Enabled
    {
        get => Config.Enabled;
        set
        {
            if (SetProperty(Config.Enabled, value, Config, (c, v) => c.Enabled = v))
                changed();
        }
    }

    public string Program
    {
        get => (Config as ProgramActionConfig)?.Program ?? string.Empty;
        set => Update<ProgramActionConfig>(c => c.Program = value);
    }

    public string Args
    {
        get => (Config as ProgramActionConfig)?.Args ?? string.Empty;
        set => Update<ProgramActionConfig>(c => c.Args = value);
    }

    public string Script
    {
        get => Config switch { PowershellActionConfig p => p.Script, ShellActionConfig s => s.Script, _ => string.Empty };
        set
        {
            if (Config is PowershellActionConfig p)
                p.Script = value;
            else if (Config is ShellActionConfig s)
                s.Script = value;
            Changed();
        }
    }

    public string Shell
    {
        get => (Config as ShellActionConfig)?.Shell ?? string.Empty;
        set => Update<ShellActionConfig>(c => c.Shell = value);
    }

    public string MuteColor
    {
        get => Config switch { AuraSyncActionConfig a => a.MuteColor, OpenRgbActionConfig o => o.MuteColor, _ => "#DC3545" };
        set
        {
            if (Config is AuraSyncActionConfig a)
                a.MuteColor = value;
            else if (Config is OpenRgbActionConfig o)
                o.MuteColor = value;
            Changed();
        }
    }

    public string UnmuteColor
    {
        get => Config switch { AuraSyncActionConfig a => a.UnmuteColor, OpenRgbActionConfig o => o.UnmuteColor, _ => "#007BFF" };
        set
        {
            if (Config is AuraSyncActionConfig a)
                a.UnmuteColor = value;
            else if (Config is OpenRgbActionConfig o)
                o.UnmuteColor = value;
            Changed();
        }
    }

    private void Update<T>(Action<T> update)
        where T : ActionConfig
    {
        if (Config is T typed)
        {
            update(typed);
            Changed();
        }
    }

    private void Changed()
    {
        OnPropertyChanged(string.Empty);
        changed();
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith('#')) ?? "(empty)";
        return line.Length > 60 ? line[..57] + "…" : line;
    }
}

/// <summary>A profile: microphones, feedback, automation and actions.</summary>
public sealed partial class ProfileViewModel : ObservableObject
{
    private readonly ISettingsHost _host;
    private readonly Action _changed;

    public ProfileViewModel(ISettingsHost host, ProfileConfig config, IReadOnlyList<DeviceOption> devices, Action changed)
    {
        _host = host;
        Config = config;
        _changed = changed;
        Microphones = new ObservableCollection<MicrophoneViewModel>(config.Microphones.Select(m => CreateMic(m, devices)));
        Actions = new ObservableCollection<ActionViewModel>(config.Actions.Select(CreateAction));
        LinkedApps = new ObservableCollection<string>(config.LinkedApps.Select(a => a.Match));
        AutoExitApps = new ObservableCollection<string>(config.AutoExitApps.Select(a => a.Match));
        PauseHotkeysApps = new ObservableCollection<string>(config.PauseHotkeysApps.Select(a => a.Match));
        _devices = devices;
    }

    private readonly IReadOnlyList<DeviceOption> _devices;

    public ProfileConfig Config { get; }

    public ObservableCollection<MicrophoneViewModel> Microphones { get; }

    public ObservableCollection<ActionViewModel> Actions { get; }

    public ObservableCollection<string> LinkedApps { get; }

    public ObservableCollection<string> AutoExitApps { get; }

    public ObservableCollection<string> PauseHotkeysApps { get; }

    [ObservableProperty]
    public partial bool IsDefault { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    public string Name
    {
        get => Config.Name;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value == Config.Name)
                return;
            Renamed?.Invoke(this, Config.Name, value.Trim());
        }
    }

    public event Action<ProfileViewModel, string, string>? Renamed;

    internal void NotifyRenamed() => OnPropertyChanged(nameof(Name));

    public bool HasMultipleMicrophones => Microphones.Count > 1;

    public bool OverlayAvailable => Microphones.Count == 1;

    private MicrophoneViewModel CreateMic(MicrophoneConfig config, IReadOnlyList<DeviceOption> devices) =>
        new(_host, config, devices, Changed, RemoveMic);

    private ActionViewModel CreateAction(ActionConfig config)
    {
        ActionViewModel? vm = null;
        vm = new ActionViewModel(config, Changed, a =>
        {
            Config.Actions.Remove(a.Config);
            Actions.Remove(a);
            Changed();
        });
        return vm;
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(HasMultipleMicrophones));
        OnPropertyChanged(nameof(OverlayAvailable));
        _changed();
    }

    [RelayCommand]
    private void AddMicrophone()
    {
        var config = new MicrophoneConfig { Device = DeviceSelector.Default };
        Config.Microphones.Add(config);
        Microphones.Add(CreateMic(config, _devices));
        Changed();
    }

    private void RemoveMic(MicrophoneViewModel mic)
    {
        if (Microphones.Count <= 1)
            return;
        Config.Microphones.Remove(mic.Config);
        Microphones.Remove(mic);
        Changed();
    }

    [RelayCommand]
    private void AddAction(string type)
    {
        ActionConfig config = type switch
        {
            "Program" => new ProgramActionConfig(),
            "Powershell" => new PowershellActionConfig { Script = DefaultPowershell },
            "AuraSync" => new AuraSyncActionConfig { MuteColor = "#DC3545", UnmuteColor = "#007BFF" },
            "OpenRGB" => new OpenRgbActionConfig(),
            _ => new ShellActionConfig { Shell = _host.IsWindows ? "cmd" : "sh", Script = _host.IsWindows ? DefaultCmd : DefaultShell },
        };
        Config.Actions.Add(config);
        Actions.Add(CreateAction(config));
        Changed();
    }

    public const string DefaultPowershell = """
        $microphone = @{
            name = '${microphone.name}';
            fullName = '${microphone.fullName}';
            state = '${microphone.state}';
            isMuted = $${microphone.isMuted};
            hotkeyTriggered = $${microphone.hotkeyTriggered};
        };

        if ($microphone.isMuted) {
            # microphone is muted
        } else {
            # microphone is not muted
        }
        """;

    public const string DefaultShell = """
        # Variables: $MICMUTE_MIC_NAME $MICMUTE_MIC_STATE $MICMUTE_MIC_ISMUTED $MICMUTE_HOTKEY_TRIGGERED
        if [ "$MICMUTE_MIC_ISMUTED" = "true" ]; then
            : # microphone is muted
        else
            : # microphone is not muted
        fi
        """;

    public const string DefaultCmd = "echo %MICMUTE_MIC_NAME% is %MICMUTE_MIC_STATE%";

    // ---- Feedback

    public bool SoundEnabled { get => Config.Sound.Enabled; set => Set(Config.Sound.Enabled, value, v => Config.Sound.Enabled = v); }

    public bool UseCustomSounds { get => Config.Sound.UseCustomSounds; set => Set(Config.Sound.UseCustomSounds, value, v => Config.Sound.UseCustomSounds = v); }

    public double SoundVolume { get => Config.Sound.Volume; set => Set(Config.Sound.Volume, (int)Math.Round(value), v => Config.Sound.Volume = v); }

    public IReadOnlyList<string> OutputDevices => ["System default", .. _host.GetOutputDevices().Select(d => d)];

    public string OutputDevice
    {
        get => Config.Sound.Device ?? "System default";
        set => Set(Config.Sound.Device, value == "System default" ? null : value, v => Config.Sound.Device = v);
    }

    public bool OsdEnabled { get => Config.Osd.Enabled; set => Set(Config.Osd.Enabled, value, v => Config.Osd.Enabled = v); }

    public bool OsdExcludeFullscreen { get => Config.Osd.ExcludeFullscreen; set => Set(Config.Osd.ExcludeFullscreen, value, v => Config.Osd.ExcludeFullscreen = v); }

    public bool OsdUseSystem { get => Config.Osd.UseSystemOsd; set => Set(Config.Osd.UseSystemOsd, value, v => Config.Osd.UseSystemOsd = v); }

    public string OsdPositionText => Config.Osd.Position is { } p ? $"Custom ({p.X:P0}, {p.Y:P0})" : "Bottom center";

    [RelayCommand]
    private async Task PickOsdPosition()
    {
        var position = await _host.PickOsdPositionAsync(Config.Osd, true);
        Config.Osd.Position = position;
        if (position is not null)
            Config.Osd.UseSystemOsd = false;
        OnPropertyChanged(nameof(OsdPositionText));
        OnPropertyChanged(nameof(OsdUseSystem));
        _changed();
    }

    [RelayCommand]
    private void ResetOsdPosition()
    {
        Config.Osd.Position = null;
        OnPropertyChanged(nameof(OsdPositionText));
        _changed();
    }

    public bool OverlayEnabled { get => Config.Overlay.Enabled; set => Set(Config.Overlay.Enabled, value, v => Config.Overlay.Enabled = v); }

    public static IReadOnlyList<Choice<OverlayShowWhen>> OverlayShowOptions { get; } =
    [
        new(Core.Config.OverlayShowWhen.Always, "Always"),
        new(Core.Config.OverlayShowWhen.Muted, "Only when muted"),
        new(Core.Config.OverlayShowWhen.Unmuted, "Only when unmuted"),
    ];

    public Choice<OverlayShowWhen> OverlayShowWhen
    {
        get => OverlayShowOptions.First(o => o.Value == Config.Overlay.ShowWhen);
        set => Set(Config.Overlay.ShowWhen, value?.Value ?? Core.Config.OverlayShowWhen.Always, v => Config.Overlay.ShowWhen = v);
    }

    public bool OverlayLightTheme { get => Config.Overlay.Theme == OverlayTheme.Light; set => Set(Config.Overlay.Theme, value ? OverlayTheme.Light : OverlayTheme.Dark, v => Config.Overlay.Theme = v); }

    public double OverlaySize { get => Config.Overlay.Size; set => Set(Config.Overlay.Size, (int)Math.Round(value), v => Config.Overlay.Size = v); }

    public bool OverlayCustomIcons { get => Config.Overlay.UseCustomIcons; set => Set(Config.Overlay.UseCustomIcons, value, v => Config.Overlay.UseCustomIcons = v); }

    public bool ActivityIndicator { get => Config.Overlay.ActivityIndicator.Enabled; set => Set(Config.Overlay.ActivityIndicator.Enabled, value, v => Config.Overlay.ActivityIndicator.Enabled = v); }

    public double ActivityThreshold { get => Config.Overlay.ActivityIndicator.Threshold; set => Set(Config.Overlay.ActivityIndicator.Threshold, (int)Math.Round(value), v => Config.Overlay.ActivityIndicator.Threshold = v); }

    // ---- Automation

    public double PttDelay { get => Config.PttDelayMs; set => Set(Config.PttDelayMs, (int)Math.Round(value), v => Config.PttDelayMs = v); }

    public bool VolumeLockEnabled
    {
        get => Config.VolumeLock is not null;
        set
        {
            Set(Config.VolumeLock, value ? (Config.VolumeLock ?? 80) : null, v => Config.VolumeLock = v);
            OnPropertyChanged(nameof(VolumeLock));
        }
    }

    public double VolumeLock { get => Config.VolumeLock ?? 80; set => Set(Config.VolumeLock, (int?)Math.Round(value), v => Config.VolumeLock = v); }

    public bool AfkEnabled
    {
        get => Config.AfkTimeoutMs > 0;
        set
        {
            Set(Config.AfkTimeoutMs, value ? (Config.AfkTimeoutMs > 0 ? Config.AfkTimeoutMs : 5 * 60_000) : 0, v => Config.AfkTimeoutMs = v);
            OnPropertyChanged(nameof(AfkMinutes));
        }
    }

    public double AfkMinutes
    {
        get => Config.AfkTimeoutMs > 0 ? Math.Round(Config.AfkTimeoutMs / 60_000.0, 1) : 5;
        set => Set(Config.AfkTimeoutMs, (long)Math.Round(Math.Max(0.1, value) * 60_000), v => Config.AfkTimeoutMs = v);
    }

    public bool LinkedAppsForegroundOnly { get => Config.LinkedAppsForegroundOnly; set => Set(Config.LinkedAppsForegroundOnly, value, v => Config.LinkedAppsForegroundOnly = v); }

    public IReadOnlyList<AppOption> RunningApps => _host.GetRunningApps(!Config.LinkedAppsForegroundOnly);

    [RelayCommand]
    private void AddLinkedApp(object? app) => AddApp(LinkedApps, Config.LinkedApps, app);

    [RelayCommand]
    private void RemoveLinkedApp(string app) => RemoveApp(LinkedApps, Config.LinkedApps, app);

    [RelayCommand]
    private void AddAutoExitApp(object? app) => AddApp(AutoExitApps, Config.AutoExitApps, app);

    [RelayCommand]
    private void RemoveAutoExitApp(string app) => RemoveApp(AutoExitApps, Config.AutoExitApps, app);

    [RelayCommand]
    private void AddPauseApp(object? app) => AddApp(PauseHotkeysApps, Config.PauseHotkeysApps, app);

    [RelayCommand]
    private void RemovePauseApp(string app) => RemoveApp(PauseHotkeysApps, Config.PauseHotkeysApps, app);

    private void AddApp(ObservableCollection<string> list, List<AppMatcher> config, object? app)
    {
        var match = app switch
        {
            AppOption option => option.Match,
            string text => text.Trim(),
            _ => null,
        };
        if (string.IsNullOrWhiteSpace(match) || list.Contains(match, StringComparer.OrdinalIgnoreCase))
            return;
        list.Add(match);
        config.Add(new AppMatcher(match));
        _changed();
    }

    private void RemoveApp(ObservableCollection<string> list, List<AppMatcher> config, string app)
    {
        list.Remove(app);
        config.RemoveAll(a => a.Match == app);
        _changed();
    }

    private void Set<T>(T current, T value, Action<T> apply, [System.Runtime.CompilerServices.CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value))
            return;
        apply(value);
        OnPropertyChanged(property);
        _changed();
    }
}
