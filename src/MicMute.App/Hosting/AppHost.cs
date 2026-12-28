using Avalonia.Threading;
using MicMute.Core;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Ipc;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Core.Platform.Input;
using MicMute.Core.Resources;
using MicMute.Core.Runtime;

namespace MicMute.App.Hosting;

/// <summary>
/// The composition root: loads the config (importing a MicMute 1.x one once), creates the platform
/// layer and the core service on its own event loop, opens the single-instance control channel and
/// shows the settings window when needed.
/// </summary>
internal sealed partial class AppHost
{
    private const string Source = "Host";

    private readonly App _app;
    private readonly LaunchOptions _options;
    private readonly AppPaths _paths;
    private readonly ConfigStore _store;
    private readonly EventLoopDispatcher _dispatcher = new();
    private readonly HotkeyEngine _engine;
    private readonly List<TaskCompletionSource<StatusSnapshot>> _statusWaiters = [];
    private PlatformServices _platform = null!;
    private MicMuteService _service = null!;
    private ControlServer? _control;
    private MigrationReport? _migrationReport;
    private Action<StatusSnapshot>? _notifyDBus;
    private AppState _state = new();

    private AppHost(App app, LaunchOptions options, AppPaths paths)
    {
        _app = app;
        _options = options;
        _paths = paths;
        _engine = new HotkeyEngine(_dispatcher.Post);
        _store = new ConfigStore(paths, new LegacyConfigImporter(LegacyImportOptions()));
    }

    /// <summary>Raised on the UI thread after the microphone state, profile or pause state changes.</summary>
    public event Action? StatusChanged;

    internal PlatformServices Services => _platform;

    internal MicMuteService Service => _service;

    internal EventLoopDispatcher CoreDispatcher => _dispatcher;

    internal HotkeyEngine Engine => _engine;

    internal AppPaths Paths => _paths;

    public static async Task StartAsync(App app, LaunchOptions options, AppPaths paths)
    {
        try
        {
            await new AppHost(app, options, paths).InitializeAsync();
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Startup failed", ex);
            throw;
        }
    }

    private async Task InitializeAsync()
    {
        var result = LoadConfig();
        var config = result.Config;
        _state = _store.LoadState();
        _app.ApplyTheme(config.Theme);
        ApplyLanguage(config.Language);

        _platform = await CreatePlatformAsync(config);
        AddIntegrations(config);
        UpgradePositions(config);

        _service = CreateService(config);
        _dispatcher.Invoke(() =>
        {
            _service.Start(_options.Profile);
            return 0;
        });

        RestoreOnExit();
        ShowSettingsOnReopen();

        _control = new ControlServer(_paths, HandleCommandAsync);
        if (!_control.Start())
        {
            Log.Warn(Source, "Another MicMute instance owns the control channel");
        }

        WatchConfigFile();
        StartUpdateChecks();
        if (OperatingSystem.IsLinux())
        {
            SyncAppImageMenuEntry();
        }

        // A new config starts the setup, which asks for any permission itself; so does one just
        // imported from 1.x, to show what came over and let each part be checked.
        var needsPermission = _platform.Input.Status == InputBackendStatus.NeedsPermission;
        if (!_options.Background && result.Status is ConfigLoadStatus.Created or ConfigLoadStatus.Migrated)
        {
            ShowSetup();
        }
        else if (!_options.Background && needsPermission)
        {
            ShowSettings("permissions");
        }
    }

    private ConfigLoadResult LoadConfig()
    {
        var result = _store.Load();
        if (result.Status == ConfigLoadStatus.Created && FindLegacyConfig() is { } legacy)
        {
            Log.Info(Source, $"Found a MicMute 1.x config at {legacy}; importing it");
            result = _store.ImportLegacy(legacy);
        }

        if (result.Migration is MigrationReport report)
        {
            _migrationReport = report;
        }

        if (result.Status == ConfigLoadStatus.Failed)
        {
            Log.Warn(Source, $"Using defaults: {result.Error}");
        }

        return result;
    }

    private string? FindLegacyConfig()
    {
        var current = Path.GetFullPath(_paths.ConfigFile);
        return LegacyConfigLocator.FindCandidates(LegacyInstallDirectories())
            .FirstOrDefault(candidate => !string.Equals(Path.GetFullPath(candidate), current, StringComparison.OrdinalIgnoreCase));
    }

    private MicMuteService CreateService(AppConfig config)
    {
        var service = new MicMuteService(_platform, _dispatcher, _engine, config)
        {
            Shell = this,
            DebugMode = _options.Debug,
            ConfigPath = _paths.ConfigFile,
            IsElevated = IsProcessElevated(),
            FindCustomSound = kind => BuiltInResources.FindCustomFile(_paths.AssetSearchDirectories, BuiltInResources.SoundName(kind), ".wav", ".mp3", ".ogg", ".flac"),
            FindCustomOverlayIcon = muted => BuiltInResources.FindCustomFile(_paths.AssetSearchDirectories, muted ? "overlay_mute" : "overlay_unmute", ".png", ".ico", ".jpg", ".jpeg"),
        };
        service.StatusChanged += OnStatusChanged;
        service.ConfigChanged += () => _store.Save(service.Config);
        return service;
    }

    private void WatchConfigFile()
    {
        _store.ExternalChange += () =>
        {
            var reload = _store.Load();
            if (reload.Status == ConfigLoadStatus.Loaded)
            {
                _dispatcher.Post(() => ApplyToService(reload.Config));
            }
        };
        _store.StartWatching();
    }

    private void OnStatusChanged()
    {
        var status = _service.GetStatus();
        _notifyDBus?.Invoke(status);
        foreach (var waiter in _statusWaiters)
        {
            waiter.TrySetResult(status);
        }

        _statusWaiters.Clear();
        Dispatcher.UIThread.Post(() => StatusChanged?.Invoke());
    }

    internal MigrationReport? TakeMigrationReport()
    {
        var report = _migrationReport;
        _migrationReport = null;
        return report;
    }

    /// <summary>Saves settings from the UI and applies them (swapping the Linux hotkey method if it changed).</summary>
    internal void ApplySettings(AppConfig config)
    {
        Dispatcher.UIThread.Post(() => _app.ApplyTheme(config.Theme));
        _dispatcher.Post(() =>
        {
            // The settings window never edits where the overlay was dragged, and its copy of the
            // config may predate a drag: keep the live positions.
            foreach (var profile in config.Profiles)
            {
                if (_service.Config.FindProfile(profile.Name) is { } live)
                {
                    profile.Overlay.Positions = [.. live.Overlay.Positions];
                }
            }

            _store.Save(config);
            if (config.Hotkeys.LinuxBackend != _service.Config.Hotkeys.LinuxBackend && OperatingSystem.IsLinux())
            {
                SwapLinuxInput(config.Hotkeys.LinuxBackend);
            }

            ApplyToService(config);
        });
    }

    /// <summary>
    /// On the core thread. A language change is applied on the UI thread, where the localizer
    /// updates bound text, and then the tray menu and the settings window follow it.
    /// </summary>
    private void ApplyToService(AppConfig config)
    {
        _service.ApplyConfig(config);
        Dispatcher.UIThread.Post(() =>
        {
            if (ApplyLanguage(config.Language))
            {
                _dispatcher.Post(_service.RefreshTray);
                RebuildSettingsWindow();
                RebuildSetupWindow();
            }
        });
    }
}