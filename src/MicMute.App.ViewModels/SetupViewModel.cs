using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Core.Migration;
using MicMute.Core.Platform.Audio;
using RentADeveloper.ResXLocalization;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace MicMute.App.ViewModels;

/// <summary>
/// The first-run setup: a few short pages over the basics (microphone, hotkey, feedback, startup).
/// It edits the active profile through a <see cref="SettingsViewModel"/>, so each choice is saved
/// and applied as it's made, like in the settings window, and a new hotkey works right away.
/// </summary>
public sealed partial class SetupViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsHost _host;

    /// <summary>Permission rows the setup shows (IDs and titles: an action can change a row's ID).</summary>
    private readonly HashSet<string> _permissionRows = new(StringComparer.Ordinal);

    private IDisposable? _levelWatch;
    private long _speakingUntilMs;

    /// <summary>Direct input access was missing when the setup opened, so the hotkey page offers it.</summary>
    private readonly bool _offersDirectInput;

    /// <summary>The config already came from 1.x (now or on an earlier run): nothing left to import.</summary>
    private readonly bool _wasImported;

    public SetupViewModel(ISettingsHost host, AppConfig config)
    {
        _host = host;
        Settings = new SettingsViewModel(host, config);
        Profile = Settings.SelectedProfile;
        Microphone = Profile.Microphones[0];
        Level = new MicLevelMonitor(host, () => [Microphone.SelectedDevice.Selector]);

        _offersDirectInput = Settings.Permissions.Any(r => IsDirectInputRow(r) && NeedsAction(r));
        _wasImported = config.MigratedFrom is not null;

        // Only rows that ask for something now; once shown, a row stays as it turns into a check mark.
        foreach (var row in Settings.Permissions.Where(NeedsAction))
        {
            _permissionRows.Add(row.Id);
            _permissionRows.Add(row.Title);
        }

        UpdatePermissions();
        Settings.Permissions.CollectionChanged += OnPermissionsChanged;
        Microphone.PropertyChanged += OnMicrophoneChanged;
        Profile.MicLevel.Sampled += OnProfileLevelSampled;

        List<SetupStep> steps = [SetupStep.Welcome];
        if (Permissions.Count > 0)
        {
            steps.Add(SetupStep.Permissions);
        }

        steps.AddRange([SetupStep.Microphone, SetupStep.Hotkey]);
        if (GnomeExtension is { Status: not PermissionStatus.Ok })
        {
            steps.Add(SetupStep.GnomeExtension);
        }

        steps.AddRange([SetupStep.Feedback, SetupStep.Startup, SetupStep.Done]);
        Steps = [.. steps.Select((step, i) => new SetupStepItem(step, i + 1, StepTitle(step)))];
        ModeOptions =
        [
            .. new[] { HotkeyMode.Auto, HotkeyMode.Toggle, HotkeyMode.PushToTalk, HotkeyMode.PushToMute }
                .Select(mode => new SetupModeOption(
                    MicrophoneViewModel.Modes.First(c => c.Value == mode),
                    IsRecommended: mode == HotkeyMode.Auto,
                    mode == HotkeyMode.Auto ? Localizer.Current.Get(StringsKeys.setup_hotkey_auto) : null)),
        ];
        UpdateSteps();
        _ = RefreshLegacyAppAsync();
    }

    /// <summary>The setup is over: closed with Done or Skip, or to open the full settings.</summary>
    public event Action<bool>? Finished;

    /// <summary>The settings the pages edit: language, theme, startup and permissions.</summary>
    public SettingsViewModel Settings { get; }

    /// <summary>What came over from a MicMute 1.x config just imported, or null.</summary>
    public MigrationReport? Import => Settings.MigrationReport;

    /// <summary>The setup of someone coming from 1.x: its pages show the imported settings to check.</summary>
    public bool IsUpgrade => Import is not null;

    /// <summary>"MicMute 1.3.5": the version the settings were imported from.</summary>
    public string ImportedVersion => Localizer.Current.Get(StringsKeys.setup_upgrade_version, MessageArguments.FromValues(Import?.FromVersion ?? "1.x"));

    public int ProfileCount => Settings.Profiles.Count;

    /// <summary>What the import changed or left out that the user should know; the rest is in the log.</summary>
    public IReadOnlyList<string> ImportNotes =>
    [
        .. (Import?.Notes ?? [])
            .Where(n => n.Kind is MigrationNoteKind.Warning or MigrationNoteKind.Unsupported)
            .Select(n => n.Profile is null ? n.Message : $"{n.Profile}: {n.Message}"),
    ];

    public bool HasImportNotes => ImportNotes.Count > 0;

    /// <summary>Windows, where MicMute 1.x ran, and a config that didn't come from it already.</summary>
    public bool CanImportLegacy => _host.IsWindows && !IsUpgrade && !_wasImported;

    /// <summary>Why the last import failed, or null.</summary>
    [ObservableProperty]
    public partial string? ImportError { get; private set; }

    /// <summary>The profile being set up, the one in use.</summary>
    public ProfileViewModel Profile { get; }

    /// <summary>The profile's first microphone; the full settings can add more.</summary>
    public MicrophoneViewModel Microphone { get; }

    /// <summary>The chosen microphone's level, measured while the microphone page is open.</summary>
    public MicLevelMonitor Level { get; }

    /// <summary>
    /// The overlay preview's activity dot: lit while the microphone is above the threshold, and a
    /// moment longer, as the real overlay does.
    /// </summary>
    [ObservableProperty]
    public partial bool PreviewSpeaking { get; private set; }

    public IReadOnlyList<SetupStepItem> Steps { get; }

    /// <summary>The permission rows that needed something when the setup opened.</summary>
    public ObservableCollection<PermissionItem> Permissions { get; } = [];

    /// <summary>
    /// The Direct input row under the hotkey recorder (Linux, when access was missing), where a key
    /// that needs it is recorded and can be tried once it's granted. Stays as a check mark once granted.
    /// </summary>
    [ObservableProperty]
    public partial PermissionItem? DirectInput { get; private set; }

    /// <summary>The GNOME Shell extension row; null on other desktops.</summary>
    [ObservableProperty]
    public partial PermissionItem? GnomeExtension { get; private set; }

    /// <summary>The common hotkey modes; "Separate mute and unmute" is left to the full settings.</summary>
    public IReadOnlyList<SetupModeOption> ModeOptions { get; }

    [ObservableProperty]
    public partial SetupStep Step { get; set; }

    /// <summary>The furthest page reached; pages up to it can be clicked in the step list.</summary>
    [ObservableProperty]
    public partial SetupStep FurthestStep { get; set; }

    public SetupModeOption? SelectedMode
    {
        get => ModeOptions.FirstOrDefault(o => o.Mode == Microphone.Mode.Value);
        set
        {
            // The list clears its selection (null) while its items are set; that isn't a choice.
            if (value is not null)
            {
                Microphone.Mode = value.Choice;
            }
        }
    }

    private int Index => Steps.Select(s => s.Step).ToList().IndexOf(Step);

    public bool IsWelcomeStep => Step == SetupStep.Welcome;

    public bool IsPermissionsStep => Step == SetupStep.Permissions;

    public bool IsMicrophoneStep => Step == SetupStep.Microphone;

    public bool IsHotkeyStep => Step == SetupStep.Hotkey;

    public bool IsGnomeExtensionStep => Step == SetupStep.GnomeExtension;

    public bool IsFeedbackStep => Step == SetupStep.Feedback;

    public bool IsStartupStep => Step == SetupStep.Startup;

    public bool IsDoneStep => Step == SetupStep.Done;

    public bool CanGoBack => Index > 0;

    public string NextText => Localizer.Current.Get(IsWelcomeStep ? StringsKeys.setup_getStarted : StringsKeys.setup_next);

    partial void OnStepChanged(SetupStep value)
    {
        if (value > FurthestStep)
        {
            FurthestStep = value;
        }

        UpdateSteps();
        UpdateListening();
        OnPropertyChanged(nameof(IsWelcomeStep));
        OnPropertyChanged(nameof(IsPermissionsStep));
        OnPropertyChanged(nameof(IsMicrophoneStep));
        OnPropertyChanged(nameof(IsHotkeyStep));
        OnPropertyChanged(nameof(IsGnomeExtensionStep));
        OnPropertyChanged(nameof(IsFeedbackStep));
        OnPropertyChanged(nameof(IsStartupStep));
        OnPropertyChanged(nameof(IsDoneStep));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(NextText));
        if (value is SetupStep.Permissions or SetupStep.Hotkey or SetupStep.GnomeExtension)
        {
            Settings.RefreshPermissionsCommand.Execute(null);
        }
        else if (value == SetupStep.Welcome)
        {
            _ = RefreshLegacyAppAsync();
        }
        else if (value == SetupStep.Startup)
        {
            Settings.RefreshAutostart();
        }
    }

    partial void OnFurthestStepChanged(SetupStep value) => UpdateSteps();

    private void UpdateSteps()
    {
        foreach (var item in Steps)
        {
            item.IsCurrent = item.Step == Step;
            item.IsDone = item.Step != Step && item.Step <= FurthestStep && item.Step != SetupStep.Done;
            item.IsReachable = item.Step <= FurthestStep;
        }
    }

    [RelayCommand]
    private void Next()
    {
        if (Index + 1 < Steps.Count)
        {
            Step = Steps[Index + 1].Step;
        }
    }

    [RelayCommand]
    private void Back()
    {
        if (Index > 0)
        {
            Step = Steps[Index - 1].Step;
        }
    }

    [RelayCommand]
    private void GoTo(SetupStepItem? item)
    {
        if (item is { IsReachable: true })
        {
            Step = item.Step;
        }
    }

    /// <summary>Done, or Skip: the choices made so far are kept.</summary>
    [RelayCommand]
    private void Finish() => Close(openSettings: false);

    [RelayCommand]
    private void OpenSettings() => Close(openSettings: true);

    /// <summary>The host closes the window, which saves (<see cref="Flush"/>).</summary>
    private void Close(bool openSettings) => Finished?.Invoke(openSettings);

    /// <summary>
    /// Opens at <paramref name="step"/>, or the page after it when this setup leaves it out (the
    /// access page once everything is allowed), as when the window is rebuilt in another language.
    /// </summary>
    public void Resume(SetupStep step, SetupStep furthest)
    {
        FurthestStep = furthest;
        Step = Steps.First(s => s.Step >= step).Step;
    }

    /// <summary>Plays the sound for going live, through the chosen output at the set volume.</summary>
    [RelayCommand]
    private void PlaySound()
    {
        var custom = Profile.UseCustomSounds ? _host.FindCustomSound(SoundKind.Unmute) : null;
        _host.PreviewSound(SoundKind.Unmute, custom, Profile.SoundDevice, Profile.Config.Sound.Volume);
    }

    /// <summary>
    /// Imports a MicMute 1.x config the user picks. On success the host reopens the setup on the
    /// imported settings, so nothing more happens here.
    /// </summary>
    [RelayCommand]
    private async Task ImportLegacy()
    {
        ImportError = null;
        var file = await _host.PickFileAsync(
            Localizer.Current.Get(StringsKeys.setup_import_pick), Localizer.Current.Get(StringsKeys.setup_import_fileType), ["config.json", "config.ini"]);
        if (file is null)
        {
            return;
        }

        Settings.Flush(); // the language picked so far is kept
        ImportError = _host.ImportLegacyConfig(file);
    }

    /// <summary>Shows the on-screen pop-up for the microphone's current state.</summary>
    [RelayCommand]
    private void PreviewOsd() => _host.PreviewOsd(Profile.Config.Osd, Settings.IsMuted);

    private void OnProfileLevelSampled()
    {
        var now = Environment.TickCount64;
        if (Profile.MicLevel.Level > 0 && Profile.MicLevel.Level >= Profile.ActivityThreshold)
        {
            _speakingUntilMs = now + MicMuteService.ActivityHoldMs;
        }

        PreviewSpeaking = now < _speakingUntilMs;
    }

    private static bool NeedsAction(PermissionItem item) => item.Status is PermissionStatus.Required or PermissionStatus.Recommended;

    private static bool IsDirectInputRow(PermissionItem item) => item.Id == "evdev";

    private static bool IsGnomeExtensionRow(PermissionItem item) => item.Id.StartsWith("gnome-extension", StringComparison.Ordinal);

    private void OnPermissionsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdatePermissions();

    /// <summary>
    /// The GNOME extension has a page of its own and Direct input goes with the hotkey; the rest
    /// go on the access page.
    /// </summary>
    private void UpdatePermissions()
    {
        GnomeExtension = Settings.Permissions.FirstOrDefault(IsGnomeExtensionRow);
        DirectInput = _offersDirectInput ? Settings.Permissions.FirstOrDefault(IsDirectInputRow) : null;
        Permissions.Clear();
        foreach (var row in Settings.Permissions.Where(r => !IsGnomeExtensionRow(r) && !IsDirectInputRow(r)
            && (_permissionRows.Contains(r.Id) || _permissionRows.Contains(r.Title))))
        {
            _permissionRows.Add(row.Id);
            _permissionRows.Add(row.Title);
            Permissions.Add(row);
        }
    }

    private void OnMicrophoneChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MicrophoneViewModel.SelectedDevice))
        {
            // Listen to the newly chosen microphone instead.
            StopListening();
            UpdateListening();
        }
        else if (e.PropertyName == nameof(MicrophoneViewModel.Mode))
        {
            OnPropertyChanged(nameof(SelectedMode));
        }
    }

    /// <summary>The level is measured only while its page is open.</summary>
    private void UpdateListening()
    {
        if (Step != SetupStep.Microphone)
        {
            StopListening();
        }
        else
        {
            _levelWatch ??= Level.Acquire();
        }
    }

    private void StopListening()
    {
        _levelWatch?.Dispose();
        _levelWatch = null;
    }

    private static string StepTitle(SetupStep step) => Localizer.Current.Get(step switch
    {
        SetupStep.Welcome => StringsKeys.setup_step_welcome,
        SetupStep.Permissions => StringsKeys.setup_step_permissions,
        SetupStep.Microphone => StringsKeys.setup_step_microphone,
        SetupStep.Hotkey => StringsKeys.setup_step_hotkey,
        SetupStep.GnomeExtension => StringsKeys.setup_step_gnome,
        SetupStep.Feedback => StringsKeys.setup_step_feedback,
        SetupStep.Startup => StringsKeys.setup_step_startup,
        _ => StringsKeys.setup_step_done,
    });

    /// <summary>Writes pending changes now.</summary>
    public void Flush() => Settings.Flush();

    public void Dispose()
    {
        StopListening();
        Settings.Permissions.CollectionChanged -= OnPermissionsChanged;
        Microphone.PropertyChanged -= OnMicrophoneChanged;
        Profile.MicLevel.Sampled -= OnProfileLevelSampled;
        Settings.Dispose();
    }
}