using Avalonia.Controls;
using Avalonia.Threading;
using MicMute.App.Settings;
using MicMute.App.Setup;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Core.Migration;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Hosting;

/// <summary>
/// The first-run setup window: opened on a new config, and again from App settings. It and the
/// settings window each edit a copy of the config and save all of it, so only one is open at a time.
/// </summary>
internal sealed partial class AppHost
{
    private SetupWindow? _setup;

    internal SetupWindow? Setup => _setup;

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
        if (_setup is not { DataContext: SetupViewModel oldModel })
        {
            return;
        }

        // The new window reads the import report again, to keep showing what came from 1.x.
        _migrationReport ??= oldModel.Import;
        ReplaceSetupWindow(oldModel.Step, oldModel.FurthestStep);
    }

    /// <summary>
    /// The setup's "Import…": replaces the config with one from a MicMute 1.x config file and reopens
    /// the setup on it, keeping the language picked so far (1.x had none). Returns why it failed, or null.
    /// </summary>
    internal string? ImportLegacyConfig(string path)
    {
        var language = _dispatcher.Invoke(() => _service.Config.Language);
        var result = _store.ImportLegacy(path);
        if (result.Status != ConfigLoadStatus.Migrated)
        {
            return result.Error == ConfigStore.NotLegacyError
                ? Localizer.Current.Get(StringsKeys.setup_import_notLegacy)
                : Localizer.Current.Get(StringsKeys.setup_import_failed, MessageArguments.FromValues(result.Error ?? ""));
        }

        var config = result.Config;
        config.Language = language;
        _store.Save(config);
        _migrationReport = result.Migration as MigrationReport;
        Log.Info(Source, $"Imported the MicMute 1.x config at {path} from the setup");
        _dispatcher.Invoke(() =>
        {
            ApplyToService(config);
            return 0;
        });
        _app.ApplyTheme(config.Theme);

        if (_setup is { DataContext: SetupViewModel oldModel })
        {
            // Its copy of the config is the one just replaced: a last save would bring it back.
            oldModel.Settings.Abandon();
            Dispatcher.UIThread.Post(() => ReplaceSetupWindow(SetupStep.Welcome, SetupStep.Welcome));
        }

        return null;
    }

    /// <summary>Opens a new setup window where the current one is, on <paramref name="step"/>, and closes the old one.</summary>
    private void ReplaceSetupWindow(SetupStep step, SetupStep furthest)
    {
        if (_setup is not { } old)
        {
            return;
        }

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