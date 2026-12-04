using MicMute.App.ViewModels;

namespace MicMute.App.Services;

/// <summary>Checking for and installing updates from the About page.</summary>
internal sealed partial class SettingsHost
{
    public async Task<UpdateCheckResult> CheckForUpdatesAsync()
    {
        try
        {
            if (await host.Updater.CheckAsync() is not { } latest)
            {
                return new UpdateCheckResult($"You're on the latest version ({Version}).");
            }

            host.CoreDispatcher.Post(() => host.Service.SetAvailableUpdate(latest));
            return host.Updater.CanSelfUpdate
                ? new UpdateCheckResult($"MicMute {latest} is available.", CanInstall: true)
                : new UpdateCheckResult($"MicMute {latest} is available. Download it from GitHub or update with your package manager.");
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult($"Couldn't check for updates: {ex.Message}");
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
            return $"Couldn't install the update: {ex.Message}";
        }
    }
}