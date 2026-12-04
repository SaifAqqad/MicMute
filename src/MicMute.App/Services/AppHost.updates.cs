using MicMute.Core.Diagnostics;

namespace MicMute.App.Services;

/// <summary>Background update checks and installing updates.</summary>
internal sealed partial class AppHost
{
    public Updater Updater { get; } = new(AppEntry.Version);

    /// <summary>Saves state and removes the tray icon, then exits so the downloaded update installs.</summary>
    public void InstallUpdateAndRestart()
    {
        ReleaseResources();
        Updater.InstallAndRestart();
    }

    /// <summary>Downloads new releases in the background when MicMute can update itself; otherwise only tells the user.</summary>
    private async Task CheckForUpdatesInBackgroundAsync()
    {
        try
        {
            if (await Updater.CheckAsync() is not { } latest)
            {
                return;
            }

            _dispatcher.Post(() => _service.SetAvailableUpdate(latest));
            if (!Updater.CanSelfUpdate)
            {
                _platform.Notifications?.Notify("MicMute", $"MicMute {latest} is available. Open Settings ▸ About to update.");
                return;
            }

            await Updater.DownloadAsync();
            _platform.Notifications?.Notify("MicMute", $"MicMute {latest} is ready. It installs the next time MicMute starts, or from Settings ▸ About.");
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"Update check failed: {ex.Message}");
        }
    }
}