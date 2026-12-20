using MicMute.App.Updates;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Platform.Windows.Shell;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Hosting;

/// <summary>Background update checks and installing updates.</summary>
internal sealed partial class AppHost
{
    /// <summary>MicMute starts at login and can run for weeks, so it looks again every day.</summary>
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(24);

    private Timer? _updateTimer;

    /// <summary>The newest version the user was told about, so a daily check doesn't repeat itself.</summary>
    private string? _announcedUpdate;

    public Updater Updater { get; } = new(AppEntry.Version, OperatingSystem.IsWindows() ? WindowsPackage.StorePageUrl : null);

    /// <summary>Saves state and removes the tray icon, then exits so the downloaded update installs.</summary>
    public void InstallUpdateAndRestart()
    {
        ReleaseResources();
        Updater.InstallAndRestart();
    }

    /// <summary>
    /// Checks shortly after startup and then daily; each check reads the setting, which can change in
    /// between. Not in the Store build, which the Store updates.
    /// </summary>
    private void StartUpdateChecks()
    {
        if (Updater.StorePageUrl is null)
        {
            _updateTimer = new Timer(_ => _ = CheckForUpdatesInBackgroundAsync(), null, TimeSpan.FromSeconds(10), UpdateCheckInterval);
        }
    }

    /// <summary>Downloads new releases in the background when MicMute can update itself; otherwise only tells the user.</summary>
    private async Task CheckForUpdatesInBackgroundAsync()
    {
        try
        {
            if (_service.Config.UpdateCheck == UpdateCheckMode.Off || Updater.IsDownloaded
                || await Updater.CheckAsync() is not { } latest)
            {
                return;
            }

            _dispatcher.Post(() => _service.SetAvailableUpdate(latest));
            if (latest == _announcedUpdate)
            {
                return;
            }
            if (!Updater.CanSelfUpdate)
            {
                _platform.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.update_notify_available, MessageArguments.FromValues(latest)));
                _announcedUpdate = latest;
                return;
            }

            await Updater.DownloadAsync();
            _platform.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.update_notify_ready, MessageArguments.FromValues(latest)));
            _announcedUpdate = latest;
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"Update check failed: {ex.Message}");
        }
    }
}