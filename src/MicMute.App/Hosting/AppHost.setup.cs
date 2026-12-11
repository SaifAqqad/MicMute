using Avalonia.Controls;
using Avalonia.Threading;
using MicMute.App.Settings;
using MicMute.App.Setup;
using MicMute.App.ViewModels;

namespace MicMute.App.Hosting;

/// <summary>
/// The first-run setup window: opened on a new config, and again from App settings. It and the
/// settings window each edit a copy of the config and save all of it, so only one is open at a time.
/// </summary>
internal sealed partial class AppHost
{
    private SetupWindow? _setup;

    public void ShowSetup() => Dispatcher.UIThread.Post(() =>
    {
        if (_setup is not null)
        {
            _setup.Activate();
            return;
        }

        // Closing saves the settings window's last changes, which the setup then starts from.
        _settings?.Close();
        _setup = CreateSetupWindow();
    });

    private SetupWindow CreateSetupWindow(Action<SetupWindow, SetupViewModel>? beforeShow = null)
    {
        WaitForCore();
        var model = new SetupViewModel(new SettingsHost(this), _service.Config);
        var window = new SetupWindow { DataContext = model };
        model.Finished += openSettings =>
        {
            window.Close();
            if (openSettings)
            {
                ShowSettings();
            }
        };
        window.Closed += (_, _) =>
        {
            model.Flush();
            model.Dispose();
            if (_setup == window)
            {
                _setup = null;
            }
        };
        beforeShow?.Invoke(window, model);
        window.Show();
        return window;
    }

    /// <summary>
    /// Reopens the setup after a language change, in the same place and on the same page, as
    /// <see cref="RebuildSettingsWindow"/> does for the settings.
    /// </summary>
    private void RebuildSetupWindow()
    {
        if (_setup is not { DataContext: SetupViewModel oldModel } old)
        {
            return;
        }

        var step = oldModel.Step;
        var furthest = oldModel.FurthestStep;
        _setup = CreateSetupWindow((window, model) =>
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = old.Position;
            window.Width = old.ClientSize.Width;
            window.Height = old.ClientSize.Height;
            window.WindowState = old.WindowState;
            model.Resume(step, furthest);
        });
        old.Close();
    }

    /// <summary>
    /// Returns once the core thread has run what was posted to it before, such as a save from a
    /// window that just closed, so a new window starts from the config as it is now.
    /// </summary>
    private void WaitForCore() => _dispatcher.Invoke(() => 0);
}