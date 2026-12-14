using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Audio;
using RentADeveloper.ResXLocalization;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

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
        Actions.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasActions));
        SoundSlots =
        [
            new(host, this, SoundKind.Mute, Localizer.Current.Get(StringsKeys.sounds_slot_mute), Localizer.Current.Get(StringsKeys.sounds_slot_mute_desc)),
            new(host, this, SoundKind.Unmute, Localizer.Current.Get(StringsKeys.sounds_slot_unmute), Localizer.Current.Get(StringsKeys.sounds_slot_unmute_desc)),
            new(host, this, SoundKind.PttOn, Localizer.Current.Get(StringsKeys.sounds_slot_pttOn), Localizer.Current.Get(StringsKeys.sounds_slot_pttOn_desc)),
            new(host, this, SoundKind.PttOff, Localizer.Current.Get(StringsKeys.sounds_slot_pttOff), Localizer.Current.Get(StringsKeys.sounds_slot_pttOff_desc)),
        ];
        IconSlots = [new(host, this, muted: true), new(host, this, muted: false)];
        _afkUnitMs = config.AfkTimeoutMs > 0 && config.AfkTimeoutMs % 60_000 != 0 ? 1000 : 60_000;
        MicLevel = new MicLevelMonitor(host, () => [.. Config.Microphones.Select(m => m.Device)]);
    }

    /// <summary>The profile's microphone level, shown under the activity dot's and the idle mute's sound thresholds.</summary>
    public MicLevelMonitor MicLevel { get; }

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
            {
                return;
            }

            Renamed?.Invoke(this, Config.Name, value.Trim());
        }
    }

    public event Action<ProfileViewModel, string, string>? Renamed;

    internal void NotifyRenamed() => OnPropertyChanged(nameof(Name));

    public bool HasMultipleMicrophones => Microphones.Count > 1;

    public bool HasActions => Actions.Count > 0;

    /// <summary>Aura Sync needs ASUS's Windows-only SDK.</summary>
    public bool IsWindows => _host.IsWindows;

    /// <summary>What a new script runs with, named on its "Add an action" tile.</summary>
    public string DefaultScriptShell => _host.IsWindows ? "PowerShell" : "sh";

    /// <summary>One microphone, though it may have several entries (one per hotkey).</summary>
    public bool OverlayAvailable => Config.GroupMicrophones().Count == 1;

    /// <summary>
    /// Why the desktop can't show the overlay (GNOME without the MicMute extension), or how it falls
    /// short there (an X11 window on Wayland, no compositor); null when it works fully.
    /// </summary>
    public string? OverlayWarning => _host.OverlayUnavailableReason ?? _host.OverlayLimitation;

    private MicrophoneViewModel CreateMic(MicrophoneConfig config, IReadOnlyList<DeviceOption> devices) =>
        new(_host, config, devices, Changed, RemoveMic);

    private ActionViewModel CreateAction(ActionConfig config)
    {
        ActionViewModel? vm = null;
        vm = new ActionViewModel(config, _host, Changed, a =>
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
        {
            return;
        }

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
            "AuraSync" => new AuraSyncActionConfig { MuteColor = "#DC3545", UnmuteColor = "#007BFF" },
            "OpenRGB" => new OpenRgbActionConfig(),
            _ => new ShellActionConfig { Shell = _host.IsWindows ? "powershell" : "sh", Script = _host.IsWindows ? DefaultPowershell : DefaultShell },
        };
        Config.Actions.Add(config);
        var action = CreateAction(config);
        action.IsExpanded = true;
        Actions.Add(action);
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

    public bool UseCustomSounds
    {
        get => Config.Sound.UseCustomSounds;
        set
        {
            Set(Config.Sound.UseCustomSounds, value, v => Config.Sound.UseCustomSounds = v);
            SoundsChanged();
        }
    }

    public double SoundVolume { get => Config.Sound.Volume; set => Set(Config.Sound.Volume, (int)Math.Round(value), v => Config.Sound.Volume = v); }

    public IReadOnlyList<string> OutputDevices => [SystemDefaultOutput, .. _host.GetOutputDevices()];

    private static string SystemDefaultOutput => Localizer.Current.Get(StringsKeys.sound_systemDefault);

    public string OutputDevice
    {
        get => Config.Sound.Device ?? SystemDefaultOutput;
        set
        {
            // The list control clears its selection (null) while its items are swapped; that isn't a choice.
            if (value is null)
            {
                return;
            }

            Set(Config.Sound.Device, value == SystemDefaultOutput ? null : value, v => Config.Sound.Device = v);
        }
    }

    internal string? SoundDevice => Config.Sound.Device;

    public static IReadOnlyList<Choice<SoundStyle>> SoundStyles =>
    [
        new(Core.Config.SoundStyle.MatchHotkey, Localizer.Current.Get(StringsKeys.sound_style_matchHotkey)),
        new(Core.Config.SoundStyle.MuteUnmute, Localizer.Current.Get(StringsKeys.sound_style_muteUnmute)),
        new(Core.Config.SoundStyle.PushToTalk, Localizer.Current.Get(StringsKeys.sound_style_pushToTalk)),
    ];

    public Choice<SoundStyle> SoundStyle
    {
        get => SoundStyles.First(s => s.Value == Config.Sound.Style);
        set
        {
            if (value is null)
            {
                return;
            }

            Set(Config.Sound.Style, value.Value, v => Config.Sound.Style = v);
            OnPropertyChanged(nameof(SoundStyleText));
        }
    }

    public string SoundStyleText => Localizer.Current.Get(Config.Sound.Style switch
    {
        Core.Config.SoundStyle.MuteUnmute => StringsKeys.sound_style_muteUnmute_desc,
        Core.Config.SoundStyle.PushToTalk => StringsKeys.sound_style_pushToTalk_desc,
        _ => StringsKeys.sound_style_matchHotkey_desc,
    });

    // ---- Custom sounds dialog

    public IReadOnlyList<SoundSlotViewModel> SoundSlots { get; }

    [ObservableProperty]
    public partial bool SoundsDialogOpen { get; set; }

    public string CustomSoundsSummary
    {
        get
        {
            var count = SoundSlots.Count(s => s.IsCustom);
            return !UseCustomSounds || count == 0 ? Localizer.Current.Get(StringsKeys.sound_summary_builtIn)
                : count == SoundSlots.Count ? Localizer.Current.Get(StringsKeys.sound_summary_all)
                : Localizer.Current.Get(StringsKeys.sound_summary_some, MessageArguments.FromValues(count, SoundSlots.Count));
        }
    }

    internal void SoundsChanged() => OnPropertyChanged(nameof(CustomSoundsSummary));

    [RelayCommand]
    private void OpenSounds()
    {
        foreach (var slot in SoundSlots)
        {
            slot.Refresh();
        }

        SoundsChanged();
        SoundsDialogOpen = true;
    }

    [RelayCommand]
    private void CloseSounds() => SoundsDialogOpen = false;

    [RelayCommand]
    private void OpenSoundsFolder() => _host.OpenFolder(_host.SoundsDirectory);

    [RelayCommand]
    private void OpenIconsFolder() => _host.OpenFolder(_host.IconsDirectory);

    // ---- Custom icons dialog

    public IReadOnlyList<IconSlotViewModel> IconSlots { get; }

    [ObservableProperty]
    public partial bool IconsDialogOpen { get; set; }

    public string CustomIconsSummary
    {
        get
        {
            var count = IconSlots.Count(s => s.IsCustom);
            return !OverlayCustomIcons || count == 0 ? Localizer.Current.Get(StringsKeys.icons_summary_builtIn)
                : count == IconSlots.Count ? Localizer.Current.Get(StringsKeys.icons_summary_all)
                : IconSlots.First(s => s.IsCustom).Muted ? Localizer.Current.Get(StringsKeys.icons_summary_muted) : Localizer.Current.Get(StringsKeys.icons_summary_live);
        }
    }

    /// <summary>The image the preview shows for the muted state, or null for the built-in icon.</summary>
    public string? MutedIconPreview => OverlayCustomIcons ? IconSlots[0].File : null;

    public string? LiveIconPreview => OverlayCustomIcons ? IconSlots[1].File : null;

    /// <summary>Refreshes the summary and preview, and saves so the running indicator reloads its images.</summary>
    internal void IconsChanged()
    {
        OnPropertyChanged(nameof(CustomIconsSummary));
        OnPropertyChanged(nameof(MutedIconPreview));
        OnPropertyChanged(nameof(LiveIconPreview));
        _changed();
    }

    [RelayCommand]
    private void OpenIcons()
    {
        foreach (var slot in IconSlots)
        {
            slot.Refresh();
        }

        IconsChanged();
        IconsDialogOpen = true;
    }

    [RelayCommand]
    private void CloseIcons() => IconsDialogOpen = false;

    public bool OsdEnabled { get => Config.Osd.Enabled; set => Set(Config.Osd.Enabled, value, v => Config.Osd.Enabled = v); }

    public bool OsdExcludeFullscreen { get => Config.Osd.ExcludeFullscreen; set => Set(Config.Osd.ExcludeFullscreen, value, v => Config.Osd.ExcludeFullscreen = v); }

    /// <summary>The desktop has a pop-up of its own (KDE Plasma, or GNOME with the MicMute extension).</summary>
    public bool HasSystemOsd => _host.HasSystemOsd;

    public static IReadOnlyList<Choice<bool>> OsdStyles =>
    [
        new(true, Localizer.Current.Get(StringsKeys.osd_style_system)),
        new(false, "MicMute"),
    ];

    public Choice<bool> OsdStyle
    {
        get => OsdStyles.First(s => s.Value == OsdUsesSystem);
        set
        {
            if (value is null)
            {
                return;
            }

            Set(Config.Osd.UseSystemOsd, value.Value, v => Config.Osd.UseSystemOsd = v);
            OnPropertyChanged(nameof(OsdCanMove));
            OnPropertyChanged(nameof(OsdStyleText));
        }
    }

    // UseSystemOsd is ignored where the desktop has no pop-up; MicMute's own is used instead.
    private bool OsdUsesSystem => HasSystemOsd && Config.Osd.UseSystemOsd;

    /// <summary>Only MicMute's own pop-up can be placed; the desktop always shows its own in one spot.</summary>
    public bool OsdCanMove => !OsdUsesSystem;

    public string OsdStyleText => Localizer.Current.Get(OsdUsesSystem ? StringsKeys.osd_style_system_desc : StringsKeys.osd_style_micmute_desc);

    public string OsdPositionText => Config.Osd.Position is { } p
        ? Localizer.Current.Get(StringsKeys.osd_position_custom, MessageArguments.FromValues(p.X, p.Y))
        : Localizer.Current.Get(StringsKeys.osd_position_default);

    [RelayCommand]
    private async Task PickOsdPosition()
    {
        var position = await _host.PickOsdPositionAsync(Config.Osd, true);
        if (position is null)
        {
            return; // cancelled: keep the current position
        }

        Config.Osd.Position = position;
        OnPropertyChanged(nameof(OsdPositionText));
        _changed();
    }

    [RelayCommand]
    private void ResetOsdPosition()
    {
        Config.Osd.Position = null;
        OnPropertyChanged(nameof(OsdPositionText));
        _changed();
    }

    public bool OverlayEnabled
    {
        get => Config.Overlay.Enabled;
        set
        {
            Set(Config.Overlay.Enabled, value, v => Config.Overlay.Enabled = v);
            OnPropertyChanged(nameof(ActivityLevelShown));
        }
    }

    public static IReadOnlyList<Choice<OverlayShowWhen>> OverlayShowOptions =>
    [
        new(Core.Config.OverlayShowWhen.Always, Localizer.Current.Get(StringsKeys.overlay_show_always)),
        new(Core.Config.OverlayShowWhen.Muted, Localizer.Current.Get(StringsKeys.overlay_show_muted)),
        new(Core.Config.OverlayShowWhen.Unmuted, Localizer.Current.Get(StringsKeys.overlay_show_live)),
    ];

    public Choice<OverlayShowWhen> OverlayShowWhen
    {
        get => OverlayShowOptions.First(o => o.Value == Config.Overlay.ShowWhen);
        set
        {
            if (value is null)
            {
                return;
            }

            Set(Config.Overlay.ShowWhen, value.Value, v => Config.Overlay.ShowWhen = v);
        }
    }

    public static IReadOnlyList<Choice<OverlayTheme>> OverlayStyles =>
    [
        new(OverlayTheme.Dark, Localizer.Current.Get(StringsKeys.common_dark)),
        new(OverlayTheme.Light, Localizer.Current.Get(StringsKeys.common_light)),
    ];

    public Choice<OverlayTheme> OverlayStyle
    {
        get => OverlayStyles.First(s => s.Value == Config.Overlay.Theme);
        set
        {
            if (value is null)
            {
                return;
            }

            Set(Config.Overlay.Theme, value.Value, v => Config.Overlay.Theme = v);
            OnPropertyChanged(nameof(OverlayLightTheme));
        }
    }

    public bool OverlayLightTheme => Config.Overlay.Theme == OverlayTheme.Light;

    /// <inheritdoc cref="ISettingsHost.OverlayOverFullscreenIsOptional"/>
    public bool OverlayOverFullscreenIsOptional => _host.OverlayOverFullscreenIsOptional;

    public bool OverlayOverFullscreen { get => Config.Overlay.OverFullscreen; set => Set(Config.Overlay.OverFullscreen, value, v => Config.Overlay.OverFullscreen = v); }

    public double OverlaySize { get => Config.Overlay.Size; set => Set(Config.Overlay.Size, (int)Math.Round(value), v => Config.Overlay.Size = v); }

    public bool OverlayCustomIcons
    {
        get => Config.Overlay.UseCustomIcons;
        set
        {
            Set(Config.Overlay.UseCustomIcons, value, v => Config.Overlay.UseCustomIcons = v);
            OnPropertyChanged(nameof(CustomIconsSummary));
            OnPropertyChanged(nameof(MutedIconPreview));
            OnPropertyChanged(nameof(LiveIconPreview));
        }
    }

    public bool ActivityIndicator
    {
        get => Config.Overlay.ActivityIndicator.Enabled;
        set
        {
            Set(Config.Overlay.ActivityIndicator.Enabled, value, v => Config.Overlay.ActivityIndicator.Enabled = v);
            OnPropertyChanged(nameof(ActivityLevelShown));
        }
    }

    /// <summary>The activity dot's threshold is on screen, so its level bar listens.</summary>
    public bool ActivityLevelShown => OverlayEnabled && ActivityIndicator;

    public double ActivityThreshold { get => Config.Overlay.ActivityIndicator.Threshold; set => Set(Config.Overlay.ActivityIndicator.Threshold, (int)Math.Round(value), v => Config.Overlay.ActivityIndicator.Threshold = v); }

    // ---- Automation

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
            OnPropertyChanged(nameof(AfkAmount));
            OnPropertyChanged(nameof(AfkLevelShown));
        }
    }

    public static IReadOnlyList<Choice<int>> AfkUnits =>
    [
        new(1000, Localizer.Current.Get(StringsKeys.units_seconds)),
        new(60_000, Localizer.Current.Get(StringsKeys.units_minutes)),
    ];

    /// <summary>Milliseconds per unit of <see cref="AfkAmount"/>; a display choice, not stored in the config.</summary>
    private int _afkUnitMs;

    public Choice<int> AfkUnit
    {
        get => AfkUnits.First(u => u.Value == _afkUnitMs);
        set
        {
            if (value is null || value.Value == _afkUnitMs)
            {
                return;
            }

            // Same duration, new unit (5 minutes becomes 300 seconds).
            _afkUnitMs = value.Value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AfkAmount));
        }
    }

    /// <summary>
    /// The idle time in <see cref="AfkUnit"/>s. Nullable because the number box holds null while it is
    /// empty; that leaves the stored time alone, and the page puts the value back when the box loses focus.
    /// </summary>
    public decimal? AfkAmount
    {
        get => Math.Round((Config.AfkTimeoutMs > 0 ? Config.AfkTimeoutMs : 5 * 60_000) / (decimal)_afkUnitMs, 1);
        set
        {
            if (value is not { } amount)
            {
                return;
            }

            Set(Config.AfkTimeoutMs, (long)Math.Round(Math.Max(1000, amount * _afkUnitMs)), v => Config.AfkTimeoutMs = v);
        }
    }

    public static IReadOnlyList<Choice<AfkTrigger>> AfkTriggers =>
    [
        new(Core.Config.AfkTrigger.NoInput, Localizer.Current.Get(StringsKeys.behavior_idleTrigger_input)),
        new(Core.Config.AfkTrigger.Silence, Localizer.Current.Get(StringsKeys.behavior_idleTrigger_voice)),
        new(Core.Config.AfkTrigger.NoInputAndSilence, Localizer.Current.Get(StringsKeys.behavior_idleTrigger_both)),
    ];

    public Choice<AfkTrigger> AfkTrigger
    {
        get => AfkTriggers.First(t => t.Value == Config.AfkTrigger);
        set
        {
            if (value is null)
            {
                return;
            }

            Set(Config.AfkTrigger, value.Value, v => Config.AfkTrigger = v);
            OnPropertyChanged(nameof(AfkListens));
            OnPropertyChanged(nameof(AfkLevelShown));
        }
    }

    /// <summary>The idle mute's voice threshold is on screen, so its level bar listens.</summary>
    public bool AfkLevelShown => AfkEnabled && AfkListens;

    /// <summary>The idle mute listens to the microphone, so its silence level applies.</summary>
    public bool AfkListens => Config.AfkTrigger != Core.Config.AfkTrigger.NoInput;

    public double AfkSilenceThreshold { get => Config.AfkSilenceThreshold; set => Set(Config.AfkSilenceThreshold, (int)Math.Round(value), v => Config.AfkSilenceThreshold = v); }

    public bool AfkCountdown { get => Config.AfkCountdown; set => Set(Config.AfkCountdown, value, v => Config.AfkCountdown = v); }

    public bool LinkedAppsForegroundOnly { get => Config.LinkedAppsForegroundOnly; set => Set(Config.LinkedAppsForegroundOnly, value, v => Config.LinkedAppsForegroundOnly = v); }

    public IReadOnlyList<AppOption> RunningApps => _host.GetRunningApps(!Config.LinkedAppsForegroundOnly);

    /// <summary>Re-reads the running apps (the app picker calls this each time it opens).</summary>
    [RelayCommand]
    private void RefreshRunningApps() => OnPropertyChanged(nameof(RunningApps));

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
        {
            return;
        }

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
        {
            return;
        }

        apply(value);
        OnPropertyChanged(property);
        _changed();
    }
}