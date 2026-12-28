using Avalonia.Controls;
using Avalonia.Threading;
using MicMute.App.Feedback;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Shell;

namespace MicMute.App.Hosting;

/// <summary>Upgrades positions saved by older versions once their displays are connected.</summary>
internal sealed partial class AppHost
{
    // Never shown: Avalonia only gives out the screens through a window.
    private Window? _screenWatcher;
    private DispatcherTimer? _screensSettled;

    /// <summary>
    /// On the UI thread, before the service uses <paramref name="config"/>.
    /// </summary>
    private void UpgradePositions(AppConfig config)
    {
        _screenWatcher = new Window();
        var locator = new ScreenLocator(_screenWatcher.Screens);
        if (ScreenPositionUpgrade.Apply(config, ConnectedDisplays(locator)))
        {
            SaveUpgradedPositions(config);
        }

        _screensSettled = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _screensSettled.Tick += (_, _) =>
        {
            _screensSettled.Stop();
            var displays = ConnectedDisplays(locator);
            _dispatcher.Post(() =>
            {
                if (ScreenPositionUpgrade.Apply(_service.Config, displays))
                {
                    SaveUpgradedPositions(_service.Config);
                }
            });
        };
        _screenWatcher.Screens.Changed += (_, _) =>
        {
            _screensSettled.Stop();
            _screensSettled.Start();
        };
    }

    /// <summary>
    /// On Linux straight from the system: under XWayland, the screens Avalonia sees can have other names
    /// than the ones the Wayland overlay saved.
    /// </summary>
    private static IReadOnlyList<DisplayIdentity> ConnectedDisplays(ScreenLocator locator) =>
        OperatingSystem.IsLinux() ? LinuxDisplays.All() : locator.Identities;

    private void SaveUpgradedPositions(AppConfig config)
    {
        try
        {
            _store.Save(config);
            Log.Info(Source, "Tied positions saved by an older version to the connected displays");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // They still work as they are, so a read-only config is no reason not to start.
            Log.Warn(Source, $"Can't save the upgraded positions: {ex.Message}");
        }
    }
}