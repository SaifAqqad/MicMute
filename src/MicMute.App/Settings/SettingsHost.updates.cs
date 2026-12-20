using MicMute.App.ViewModels;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Settings;

/// <summary>Checking for and installing updates from the About page.</summary>
internal sealed partial class SettingsHost
{
    public string? StorePageUrl => host.Updater.StorePageUrl;

    public async Task<UpdateCheckResult> CheckForUpdatesAsync()
    {
        try
        {
            if (await host.Updater.CheckAsync() is not { } latest)
            {
                return new UpdateCheckResult(Localizer.Current.Get(StringsKeys.update_upToDate, MessageArguments.FromValues(Version)));
            }

            host.CoreDispatcher.Post(() => host.Service.SetAvailableUpdate(latest));
            return host.Updater.CanSelfUpdate
                ? new UpdateCheckResult(Localizer.Current.Get(StringsKeys.update_available, MessageArguments.FromValues(latest)), CanInstall: true)
                : new UpdateCheckResult(Localizer.Current.Get(StringsKeys.update_availableManual, MessageArguments.FromValues(latest)));
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(Localizer.Current.Get(StringsKeys.update_checkFailed, MessageArguments.FromValues(ex.Message)));
        }
    }

    public async Task<string?> InstallUpdateAsync(Action<int> progress)
    {
        try
        {
            if (!host.Updater.IsDownloaded)
            {
                await host.Updater.DownloadAsync(progress);
            }

            host.InstallUpdateAndRestart();
            return null;
        }
        catch (Exception ex)
        {
            return Localizer.Current.Get(StringsKeys.update_installFailed, MessageArguments.FromValues(ex.Message));
        }
    }
}