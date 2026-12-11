using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.ViewModels;

/// <summary>
/// After an import from MicMute 1.x: offers to close 1.x and stop it starting at sign-in, as it
/// reacts to the same hotkeys and would come back at the next sign-in.
/// </summary>
public sealed partial class SetupViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLegacyApp), nameof(LegacyTitle), nameof(LegacyButtonText))]
    public partial LegacyAppStatus LegacyApp { get; private set; }

    /// <summary>The user closed 1.x from here, so the page says it's done.</summary>
    [ObservableProperty]
    public partial bool LegacyRetired { get; private set; }

    [ObservableProperty]
    public partial string? LegacyError { get; private set; }

    public bool ShowsLegacyApp => IsUpgrade && LegacyApp.IsPresent;

    public string LegacyTitle => Localizer.Current.Get(LegacyApp.IsRunning ? StringsKeys.setup_legacy_running : StringsKeys.setup_legacy_startup);

    public string LegacyButtonText => Localizer.Current.Get(LegacyApp.IsRunning ? StringsKeys.setup_legacy_close : StringsKeys.setup_legacy_stopStartup);

    /// <summary>Looks again: the user may have quit 1.x from its tray meanwhile.</summary>
    private async Task RefreshLegacyAppAsync()
    {
        if (IsUpgrade && _host.IsWindows)
        {
            LegacyApp = await _host.GetLegacyAppAsync();
        }
    }

    [RelayCommand]
    private async Task RetireLegacyApp()
    {
        LegacyError = null;
        var error = await _host.RetireLegacyAppAsync();
        await RefreshLegacyAppAsync();
        Settings.RefreshAutostart();
        if (error is null)
        {
            LegacyRetired = true;
        }
        else
        {
            LegacyError = Localizer.Current.Get(StringsKeys.setup_legacy_failed, MessageArguments.FromValues(error));
        }
    }
}