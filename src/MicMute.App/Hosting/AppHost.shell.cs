using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using MicMute.App.Settings;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using System.Diagnostics;

namespace MicMute.App.Hosting;

/// <summary>The UI entry points the core asks for: settings, logs, config file, help and exit.</summary>
internal sealed partial class AppHost : IAppShell
{
    private readonly Lock _stateFileLock = new();
    private SettingsWindow? _settings;

    /// <summary>The open settings window, the owner for its file dialogs.</summary>
    internal SettingsWindow? Settings => _settings;

    public void ShowSettings(string? page = null) => Dispatcher.UIThread.Post(() =>
    {
        // Mid-setup (a second launch, or the tray), the setup stays: it ends in the settings anyway.
        if (_setup is not null)
        {
            _setup.Activate();
            return;
        }

        _settings ??= CreateSettingsWindow();
        if (page is not null && _settings.DataContext is SettingsViewModel model && Enum.TryParse<SettingsPage>(page, ignoreCase: true, out var target))
        {
            model.Page = target;
        }

        _settings.Activate();
    });

    private SettingsWindow CreateSettingsWindow(Action<SettingsWindow, SettingsViewModel>? beforeShow = null)
    {
        WaitForCore();
        var model = new SettingsViewModel(new SettingsHost(this), _service.Config);
        var window = new SettingsWindow { DataContext = model };
        window.Closed += (_, _) =>
        {
            model.Flush();
            model.Dispose();
            if (_settings == window)
            {
                _settings = null;
            }
        };
        beforeShow?.Invoke(window, model);
        window.Show();
        return window;
    }

    /// <summary>
    /// Reopens the settings window after a language change, in the same place and on the same
    /// page. XAML text follows the localizer by itself, but view-model text, choice lists and the
    /// layout direction are read when the window is built.
    /// </summary>
    private void RebuildSettingsWindow()
    {
        if (_settings is not { DataContext: SettingsViewModel oldModel } old)
        {
            return;
        }

        var page = oldModel.Page;
        var profile = oldModel.SelectedProfile.Name;
        _settings = CreateSettingsWindow((window, model) =>
        {
            window.WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.Manual;
            window.Position = old.Position;
            window.Width = old.ClientSize.Width;
            window.Height = old.ClientSize.Height;
            window.WindowState = old.WindowState;
            model.SelectedProfile = model.Profiles.FirstOrDefault(p => p.Name == profile) ?? model.SelectedProfile;
            model.Page = page;
        });
        old.Close();
    }

    public void ShowAbout(bool checkForUpdates = false) => ShowSettings("about");

    public void ShowLogs() => OpenPath(Path.Combine(_paths.LogDirectory, "micmute.log"));

    public void OpenConfigFile() => OpenPath(_paths.ConfigFile);

    public void OpenHelp() => OpenPath("https://github.com/SaifAqqad/MicMute#readme");

    public void Exit(int exitCode = 0)
    {
        Log.Info(Source, "Exiting");
        ReleaseResources();
        Dispatcher.UIThread.Post(() => (_app.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(exitCode));
    }

    /// <summary>Restores the microphones, saves state and removes the tray icon before the process ends.</summary>
    private int _released;

    /// <summary>Runs once: a second Quit (e.g. from the tray while already exiting) is a no-op.</summary>
    private void ReleaseResources()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }

        try
        {
            _dispatcher.Invoke(() =>
            {
                _service.Dispose();
                return 0;
            });
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Shutdown failed", ex);
        }

        _updateTimer?.Dispose();
        _control?.Dispose();
        SaveState();
        _platform.Tray?.Dispose();
        foreach (var light in _platform.Lighting)
        {
            light.Dispose();
        }
    }

    /// <summary>
    /// Saves right away, so a crash can't lose a soft-muted microphone's volume, but off the calling
    /// thread: writing to disk would delay the mute.
    /// </summary>
    private void SaveStateInBackground() => _ = Task.Run(SaveState);

    private void SaveState()
    {
        lock (_stateFileLock)
        {
            AppState copy;
            lock (_state.SoftMutedVolumes)
            {
                copy = _state.Copy();
            }

            _store.SaveState(copy);
        }
    }

    /// <summary>Opens a file or URL with the default app.</summary>
    public static void OpenPath(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
            }
            else
            {
                Process.Start(OperatingSystem.IsMacOS() ? "open" : "xdg-open", [path])?.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Can't open {path}: {ex.Message}");
        }
    }
}