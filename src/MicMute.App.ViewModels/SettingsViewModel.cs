using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Core.Migration;
using MicMute.Core.Platform.Audio;
using RentADeveloper.ResXLocalization;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

/// <summary>
/// The settings window. Works on a copy of the config and saves automatically (debounced), like
/// native settings apps; there's no Save button.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsHost _host;
    private readonly AppConfig _config;
    private readonly Timer _saveTimer;
    private bool _abandoned;
    private readonly IReadOnlyList<DeviceOption> _devices;

    /// <summary>Set only while <see cref="ShowStartOnBootAgain"/> moves the switch back.</summary>
    private bool? _startOnBootShown;

    public SettingsViewModel(ISettingsHost host, AppConfig config)
    {
        _host = host;
        _config = ConfigStore.Deserialize(ConfigStore.Serialize(config)); // private working copy
        _devices = host.GetMicrophoneOptions();
        _saveTimer = new Timer(_ => _host.Save(ConfigStore.Deserialize(ConfigStore.Serialize(_config))), null, Timeout.Infinite, Timeout.Infinite);

        Profiles = new ObservableCollection<ProfileViewModel>(_config.Profiles.Select(CreateProfile));
        SelectedProfile = Profiles.FirstOrDefault(p => p.Name == host.ActiveProfile) ?? Profiles[0];
        UpdateBadges();
        Permissions = new ObservableCollection<PermissionItem>(host.GetPermissions());
        MigrationReport = host.TakeMigrationReport();
        host.StatusChanged += OnStatusChanged;
        host.GamepadsChanged += OnGamepadsChanged;
    }

    public string Version => _host.Version;

    public string ConfigPath => _host.ConfigPath;

    public string PlatformName => _host.PlatformName;

    public bool IsWindows => _host.IsWindows;

    public bool IsLinux => _host.IsLinux;

    public bool IsMacOS => _host.IsMacOS;

    public ObservableCollection<ProfileViewModel> Profiles { get; }

    public ObservableCollection<PermissionItem> Permissions { get; }

    public MigrationReport? MigrationReport { get; private set; }

    public bool ShowMigrationReport => MigrationReport is not null;

    public IEnumerable<MigrationNote> MigrationNotes => MigrationReport?.Notes.Where(n => n.Kind != MigrationNoteKind.Info) ?? [];

    [ObservableProperty]
    public partial ProfileViewModel SelectedProfile { get; set; }

    [ObservableProperty]
    public partial SettingsPage Page { get; set; } = SettingsPage.Profile;

    /// <summary>
    /// The sidebar list's selection: the open profile, or nothing while another page is open, so
    /// clicking the profile that was open before goes back to it.
    /// </summary>
    public ProfileViewModel? SidebarProfile
    {
        get => IsProfilePage ? SelectedProfile : null;
        set
        {
            if (value is null)
            {
                return;
            }

            SelectedProfile = value;
            Page = SettingsPage.Profile;
        }
    }

    [ObservableProperty]
    public partial string? UpdateStatus { get; set; }

    /// <summary>The Microsoft Store updates this install, so MicMute doesn't look for updates itself.</summary>
    public bool UpdatesFromStore => _host.StorePageUrl is not null;

    public string? StorePageUrl => _host.StorePageUrl;

    /// <summary>True after a check found an update MicMute can install itself.</summary>
    [ObservableProperty]
    public partial bool CanInstallUpdate { get; set; }

    public bool IsProfilePage => Page == SettingsPage.Profile;

    public bool IsGeneralPage => Page == SettingsPage.General;

    public bool IsPermissionsPage => Page == SettingsPage.Permissions;

    public bool IsAboutPage => Page == SettingsPage.About;

    public MicState MicState => _host.CurrentState;

    public bool IsMuted => _host.CurrentState == MicState.Muted;

    public string MicStateText => _host.CurrentState switch
    {
        MicState.Muted => Localizer.Current.Get(StringsKeys.state_muted),
        MicState.Online => Localizer.Current.Get(StringsKeys.state_live),
        _ => Localizer.Current.Get(StringsKeys.state_noMicrophone),
    };

    public string ToggleHint => _host.CurrentState switch
    {
        MicState.Muted => Localizer.Current.Get(StringsKeys.state_clickToUnmute),
        MicState.Online => Localizer.Current.Get(StringsKeys.state_clickToMute),
        _ => Localizer.Current.Get(StringsKeys.state_checkMicrophone),
    };

    public string ActiveProfileName => _host.ActiveProfile;

    private void OnStatusChanged()
    {
        OnPropertyChanged(nameof(MicState));
        OnPropertyChanged(nameof(IsMuted));
        OnPropertyChanged(nameof(MicStateText));
        OnPropertyChanged(nameof(ToggleHint));
        OnPropertyChanged(nameof(ActiveProfileName));
        UpdateBadges();
    }

    partial void OnPageChanged(SettingsPage value)
    {
        OnPropertyChanged(nameof(IsProfilePage));
        OnPropertyChanged(nameof(IsGeneralPage));
        OnPropertyChanged(nameof(IsPermissionsPage));
        OnPropertyChanged(nameof(IsAboutPage));
        OnPropertyChanged(nameof(IsControllersPage));
        OnPropertyChanged(nameof(SidebarProfile));
        UpdateGamepadWatch();
        if (value == SettingsPage.Permissions)
            RefreshPermissions();
    }

    partial void OnSelectedProfileChanged(ProfileViewModel value)
    {
        if (value is not null)
            Page = SettingsPage.Profile;
        OnPropertyChanged(nameof(SidebarProfile));
    }

    [RelayCommand]
    private void Navigate(string page) => Page = Enum.Parse<SettingsPage>(page);

    [RelayCommand]
    private void ToggleMicrophone() => _host.ToggleMicrophone();

    [RelayCommand]
    private void DismissMigrationReport()
    {
        MigrationReport = null;
        OnPropertyChanged(nameof(ShowMigrationReport));
    }

    private ProfileViewModel CreateProfile(ProfileConfig config)
    {
        var vm = new ProfileViewModel(_host, config, _devices, ScheduleSave);
        vm.Renamed += OnRenamed;
        return vm;
    }

    private void UpdateBadges()
    {
        foreach (var profile in Profiles)
        {
            profile.IsDefault = profile.Name == _config.DefaultProfile;
            profile.IsActive = profile.Name == _host.ActiveProfile;
        }
    }

    private void OnRenamed(ProfileViewModel profile, string oldName, string newName)
    {
        if (_config.Profiles.Any(p => p.Name == newName))
        {
            return;
        }

        profile.Config.Name = newName;
        if (_config.DefaultProfile == oldName)
        {
            _config.DefaultProfile = newName;
        }

        profile.NotifyRenamed();
        ScheduleSave();
    }

    [RelayCommand]
    private void AddProfile()
    {
        var index = Profiles.Count + 1;
        string name;
        do
        {
            name = Localizer.Current.Get(StringsKeys.profile_newName, MessageArguments.FromValues(index++));
        }
        while (_config.Profiles.Any(p => p.Name == name));

        var config = ProfileConfig.CreateDefault(name);
        _config.Profiles.Add(config);
        var vm = CreateProfile(config);
        Profiles.Add(vm);
        SelectedProfile = vm;
        ScheduleSave();
    }

    [RelayCommand]
    private void DuplicateProfile(ProfileViewModel? profile)
    {
        profile ??= SelectedProfile;
        var copy = ConfigStore.Deserialize(ConfigStore.Serialize(new AppConfig { Profiles = [profile.Config] })).Profiles[0];
        var name = Localizer.Current.Get(StringsKeys.profile_copyName, MessageArguments.FromValues(profile.Name));
        var n = 2;
        while (_config.Profiles.Any(p => p.Name == name))
        {
            name = Localizer.Current.Get(StringsKeys.profile_copyNameNumbered, MessageArguments.FromValues(profile.Name, n++));
        }

        copy.Name = name;
        copy.LinkedApps.Clear();
        copy.LinkedGamepads.Clear();
        _config.Profiles.Add(copy);
        var vm = CreateProfile(copy);
        Profiles.Add(vm);
        SelectedProfile = vm;
        ScheduleSave();
    }

    [RelayCommand]
    private void DeleteProfile(ProfileViewModel? profile)
    {
        profile ??= SelectedProfile;
        if (profile.Name == _config.DefaultProfile || Profiles.Count <= 1)
        {
            return;
        }

        _config.Profiles.Remove(profile.Config);
        Profiles.Remove(profile);
        SelectedProfile = Profiles[0];
        ScheduleSave();
    }

    [RelayCommand]
    private void SetDefaultProfile(ProfileViewModel? profile)
    {
        profile ??= SelectedProfile;
        _config.DefaultProfile = profile.Name;
        UpdateBadges();
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        if (!_abandoned)
        {
            _saveTimer.Change(400, Timeout.Infinite);
        }
    }

    // ---- General settings

    public static IReadOnlyList<Choice<ThemePreference>> Themes =>
    [
        new(ThemePreference.System, Localizer.Current.Get(StringsKeys.common_matchSystem)),
        new(ThemePreference.Light, Localizer.Current.Get(StringsKeys.common_light)),
        new(ThemePreference.Dark, Localizer.Current.Get(StringsKeys.common_dark)),
    ];

    /// <summary>"Match system" (null), then every language under its own name.</summary>
    public IReadOnlyList<Choice<string?>> Languages { get; } =
    [
        new(null, Localizer.Current.Get(StringsKeys.common_matchSystem)),
        .. InterfaceLanguage.All.Select(l => new Choice<string?>(l.Code, l.NativeName)),
    ];

    /// <summary>Saved right away: the host rebuilds this window in the new language.</summary>
    public Choice<string?> Language
    {
        get => Languages.FirstOrDefault(l => string.Equals(l.Value, _config.Language, StringComparison.OrdinalIgnoreCase)) ?? Languages[0];
        set
        {
            if (value is null || string.Equals(value.Value, _config.Language, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _config.Language = value.Value;
            OnPropertyChanged();
            Flush();
        }
    }

    public Choice<ThemePreference> Theme
    {
        get => Themes.First(t => t.Value == _config.Theme);
        set
        {
            if (value is null)
            {
                return;
            }

            Set(_config.Theme, value.Value, v => _config.Theme = v);
        }
    }

    public bool MuteOnStartup { get => _config.MuteOnStartup; set => Set(_config.MuteOnStartup, value, v => _config.MuteOnStartup = v); }

    public bool SwitchProfileOsd { get => _config.SwitchProfileOsd; set => Set(_config.SwitchProfileOsd, value, v => _config.SwitchProfileOsd = v); }

    public bool ForceMicrophoneState { get => _config.ForceMicrophoneState; set => Set(_config.ForceMicrophoneState, value, v => _config.ForceMicrophoneState = v); }

    public bool NotifyForAdminApps { get => _config.NotifyForAdminApps; set => Set(_config.NotifyForAdminApps, value, v => _config.NotifyForAdminApps = v); }

    public bool CheckForUpdates { get => _config.UpdateCheck != UpdateCheckMode.Off; set => Set(_config.UpdateCheck, value ? UpdateCheckMode.On : UpdateCheckMode.Off, v => _config.UpdateCheck = v); }

    public bool VoicemeeterEnabled { get => _config.Integrations.Voicemeeter.Enabled; set => Set(_config.Integrations.Voicemeeter.Enabled, value, v => _config.Integrations.Voicemeeter.Enabled = v); }

    public bool VoicemeeterInAll { get => _config.Integrations.Voicemeeter.IncludeInAllMicrophones; set => Set(_config.Integrations.Voicemeeter.IncludeInAllMicrophones, value, v => _config.Integrations.Voicemeeter.IncludeInAllMicrophones = v); }

    public string OpenRgbHost { get => _config.Integrations.OpenRgb.Host; set => Set(_config.Integrations.OpenRgb.Host, value, v => _config.Integrations.OpenRgb.Host = v); }

    public static IReadOnlyList<Choice<LinuxHotkeyBackend>> LinuxBackends =>
    [
        new(LinuxHotkeyBackend.Auto, Localizer.Current.Get(StringsKeys.common_automatic), Localizer.Current.Get(StringsKeys.general_hotkeyMethod_auto_desc)),
        new(LinuxHotkeyBackend.Evdev, Localizer.Current.Get(StringsKeys.input_evdev), Localizer.Current.Get(StringsKeys.general_hotkeyMethod_evdev_desc)),
        new(LinuxHotkeyBackend.Portal, Localizer.Current.Get(StringsKeys.input_portal), Localizer.Current.Get(StringsKeys.general_hotkeyMethod_portal_desc)),
        new(LinuxHotkeyBackend.X11, "X11", Localizer.Current.Get(StringsKeys.general_hotkeyMethod_x11_desc)),
        new(LinuxHotkeyBackend.None, Localizer.Current.Get(StringsKeys.common_off), Localizer.Current.Get(StringsKeys.general_hotkeyMethod_off_desc)),
    ];

    public Choice<LinuxHotkeyBackend> LinuxBackend
    {
        get => LinuxBackends.First(b => b.Value == _config.Hotkeys.LinuxBackend);
        set
        {
            // The list control clears its selection (null) while its items are swapped; that isn't a choice.
            if (value is null)
            {
                return;
            }

            Set(_config.Hotkeys.LinuxBackend, value.Value, v => _config.Hotkeys.LinuxBackend = v);
        }
    }

    public bool StartOnBoot
    {
        get => _startOnBootShown ?? _host.AutostartEnabled;
        set
        {
            var error = _host.SetAutostart(value, value && StartElevated);
            AutostartError = error;
            OnPropertyChanged();
            if (error is not null && _host.AutostartEnabled != value)
            {
                ShowStartOnBootAgain(value);
            }
        }
    }

    /// <summary>
    /// Moves the switch back after turning start-at-sign-in on or off failed. A clicked switch keeps
    /// its new position until its bound value changes, and "still off" isn't a change; so report the
    /// clicked position once, then the real one, after the switch has finished its click.
    /// </summary>
    private void ShowStartOnBootAgain(bool clicked) =>
        SynchronizationContext.Current?.Post(_ =>
        {
            _startOnBootShown = clicked;
            OnPropertyChanged(nameof(StartOnBoot));
            _startOnBootShown = null;
            OnPropertyChanged(nameof(StartOnBoot));
        }, null);

    public bool SupportsElevatedAutostart => _host.SupportsElevatedAutostart;

    public bool StartElevated
    {
        get => _host.AutostartElevated;
        set
        {
            AutostartError = _host.SetAutostart(true, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(StartOnBoot));
        }
    }

    [ObservableProperty]
    public partial string? AutostartError { get; set; }

    /// <summary>Reads start-at-sign-in again, after something else changed it (removing MicMute 1.x's).</summary>
    public void RefreshAutostart()
    {
        OnPropertyChanged(nameof(StartOnBoot));
        OnPropertyChanged(nameof(StartElevated));
    }

    [RelayCommand]
    private void OpenConfigFile() => _host.OpenConfigFile();

    [RelayCommand]
    private void OpenLogs() => _host.OpenLogs();

    /// <summary>The host closes this window (which saves it) and opens the setup.</summary>
    [RelayCommand]
    private void RunSetup() => _host.ShowSetup();

    [RelayCommand]
    private void OpenUrl(string url) => _host.OpenUrl(url);

    [RelayCommand]
    private async Task CheckUpdates()
    {
        UpdateStatus = Localizer.Current.Get(StringsKeys.update_checking);
        var result = await _host.CheckForUpdatesAsync();
        UpdateStatus = result.Message;
        CanInstallUpdate = result.CanInstall;
    }

    [RelayCommand]
    private async Task InstallUpdate()
    {
        CanInstallUpdate = false;
        UpdateStatus = Localizer.Current.Get(StringsKeys.update_downloading);
        // Progress<T> reports on the UI thread it was created on.
        var progress = new Progress<int>(percent => UpdateStatus = Localizer.Current.Get(StringsKeys.update_downloadingPercent, MessageArguments.FromValues(percent)));
        var error = await _host.InstallUpdateAsync(((IProgress<int>)progress).Report);
        UpdateStatus = error;
        CanInstallUpdate = error is not null;
    }

    // ---- Permissions

    [RelayCommand]
    private Task RunPermissionAction(PermissionItem item) => RunPermissionActionAsync(item, item.Id);

    [RelayCommand]
    private Task RunSecondaryPermissionAction(PermissionItem item) =>
        item.SecondaryActionId is { } id ? RunPermissionActionAsync(item, id) : Task.CompletedTask;

    /// <summary>Runs a row's action and says under that row what came of it.</summary>
    private async Task RunPermissionActionAsync(PermissionItem item, string id)
    {
        ShowPermissionFeedback(item, Localizer.Current.Get(StringsKeys.permissions_working), isError: false);
        var result = await _host.RunPermissionActionAsync(id);
        if (result.Backend is { } backend)
        {
            LinuxBackend = LinuxBackends.First(b => b.Value == backend);
            Flush(); // apply now, so the refreshed list below shows the new method
        }

        RefreshPermissions();
        if (result.Message is { } message)
        {
            ShowPermissionFeedback(item, message, result.IsError);
        }
    }

    /// <summary>
    /// Rows are rebuilt on refresh, and an action can change a row's ID (installed → turn on), so the
    /// row is found by its title first.
    /// </summary>
    private void ShowPermissionFeedback(PermissionItem item, string message, bool isError)
    {
        var row = Permissions.FirstOrDefault(p => p.Title == item.Title) ?? Permissions.FirstOrDefault(p => p.Id == item.Id);
        if (row is not null)
        {
            Permissions[Permissions.IndexOf(row)] = row with { Feedback = message, FeedbackIsError = isError };
        }
    }

    [RelayCommand]
    private void RefreshPermissions()
    {
        Permissions.Clear();
        foreach (var item in _host.GetPermissions())
        {
            Permissions.Add(item);
        }
    }

    /// <summary>
    /// Shows what was allowed outside the app, when the user comes back to its window. Rows that
    /// didn't change are left alone, so they keep what their last action said.
    /// </summary>
    public void UpdateChangedPermissions()
    {
        var items = _host.GetPermissions();
        if (!items.Select(i => i.Id).SequenceEqual(Permissions.Select(p => p.Id)))
        {
            RefreshPermissions();
            return;
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (Permissions[i] with { Feedback = null, FeedbackIsError = false } != items[i])
            {
                Permissions[i] = items[i];
            }
        }
    }

    private void Set<T>(T current, T value, Action<T> apply, [System.Runtime.CompilerServices.CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value))
        {
            return;
        }

        apply(value);
        OnPropertyChanged(property);
        ScheduleSave();
    }

    /// <summary>Writes pending changes immediately (window closing).</summary>
    public void Flush()
    {
        _saveTimer.Change(Timeout.Infinite, Timeout.Infinite);
        if (!_abandoned)
        {
            _host.Save(ConfigStore.Deserialize(ConfigStore.Serialize(_config)));
        }
    }

    /// <summary>
    /// Drops changes not saved yet and saves nothing more: the config was replaced under this copy
    /// (a MicMute 1.x import), which a last save would undo.
    /// </summary>
    public void Abandon()
    {
        _abandoned = true;
        _saveTimer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    public void Dispose()
    {
        _host.StatusChanged -= OnStatusChanged;
        _host.GamepadsChanged -= OnGamepadsChanged;
        _gamepadWatch?.Dispose();
        _saveTimer.Dispose();
    }
}