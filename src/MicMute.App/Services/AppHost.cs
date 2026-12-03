using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using MicMute.App.ViewModels;
using MicMute.App.Views;
using MicMute.Core;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Ipc;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Core.Resources;
using MicMute.Core.Runtime;
using MicMute.Integrations.OpenRgb;

namespace MicMute.App.Services;

/// <summary>
/// Composition root: config + one-time migration, the platform layer, the core service on its own
/// event loop, the single-instance control channel, and the UI (settings window, OSD, overlay).
/// </summary>
internal sealed partial class AppHost : IAppShell
{
    private const string Source = "Host";

    private readonly App _app;
    private readonly LaunchOptions _options;
    private readonly AppPaths _paths;
    private readonly ConfigStore _store;
    private readonly EventLoopDispatcher _dispatcher = new();
    private readonly HotkeyEngine _engine;
    private PlatformServices _platform = null!;
    private MicMuteService _service = null!;
    private ControlServer? _control;
    private SettingsWindow? _settings;
    private MigrationReport? _migrationReport;
    private Action<StatusSnapshot>? _notifyDBus;
    private AppState _state = new();

    private AppHost(App app, LaunchOptions options, AppPaths paths)
    {
        _app = app;
        _options = options;
        _paths = paths;
        _engine = new HotkeyEngine(_dispatcher.Post);
        _store = new ConfigStore(paths, new LegacyConfigImporter(LegacyOptions()));
    }

    public static AppHost? Current { get; private set; }

    public event Action? StatusChanged;

    public static async Task StartAsync(App app, LaunchOptions options, AppPaths paths)
    {
        var host = new AppHost(app, options, paths);
        Current = host;
        try
        {
            await host.InitializeAsync();
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Startup failed", ex);
            throw;
        }
    }

    private LegacyImportOptions LegacyOptions()
    {
        if (OperatingSystem.IsWindows())
            return MicMute.Platform.Windows.WindowsPlatform.LegacyImportOptions(_paths.ConfigDirectory);
        return new LegacyImportOptions { AssetDestinationDirectory = _paths.ConfigDirectory };
    }

    private async Task InitializeAsync()
    {
        var result = _store.Load();
        if (result.Status == ConfigLoadStatus.Created && FindLegacyConfig() is { } legacy)
        {
            Log.Info(Source, $"Found a MicMute 1.x config at {legacy}; importing it");
            result = _store.ImportLegacy(legacy);
        }
        if (result.Migration is MigrationReport report)
            _migrationReport = report;
        if (result.Status == ConfigLoadStatus.Failed)
            Log.Warn(Source, $"Using defaults: {result.Error}");

        var config = result.Config;
        _state = _store.LoadState();
        _app.ApplyTheme(config.Theme);

        _platform = await CreatePlatformAsync(config);
        _platform.Lighting.Add(new OpenRgbLighting(config.Integrations.OpenRgb.Host, config.Integrations.OpenRgb.Port));
        AddWindowsIntegrations(config);

        _service = new MicMuteService(_platform, _dispatcher, _engine, config)
        {
            Shell = this,
            DebugMode = _options.Debug,
            ConfigPath = _paths.ConfigFile,
            IsElevated = OperatingSystem.IsWindows() && MicMute.Platform.Windows.Shell.WindowsAutostart.IsProcessElevated(),
            FindCustomSound = kind => BuiltInResources.FindCustomFile(_paths.AssetSearchDirectories, BuiltInResources.SoundName(kind), ".wav", ".mp3", ".ogg", ".flac"),
            FindCustomOverlayIcon = muted => BuiltInResources.FindCustomFile(_paths.AssetSearchDirectories, muted ? "overlay_mute" : "overlay_unmute", ".png", ".ico", ".jpg", ".jpeg"),
        };
        _service.StatusChanged += OnStatusChanged;
        _service.ConfigChanged += () => _store.Save(_service.Config);

        _dispatcher.Invoke(() =>
        {
            _service.Start(_options.Profile);
            return 0;
        });

        _control = new ControlServer(_paths, HandleCommandAsync);
        if (!_control.Start())
            Log.Warn(Source, "Another MicMute instance owns the control channel");

        _store.ExternalChange += () =>
        {
            var reload = _store.Load();
            if (reload.Status == ConfigLoadStatus.Loaded)
                _dispatcher.Post(() => _service.ApplyConfig(reload.Config));
        };
        _store.StartWatching();

        if (config.UpdateCheck == UpdateCheckMode.On)
            _ = Task.Delay(TimeSpan.FromSeconds(10)).ContinueWith(_ => BackgroundUpdateCheckAsync());

        // First run (or right after the 1.x import) opens the settings, like v1.
        var firstRun = result.Status is ConfigLoadStatus.Created or ConfigLoadStatus.Migrated;
        var needsPermission = _platform.Input.Status == InputBackendStatus.NeedsPermission;
        if (!_options.Background && (firstRun || needsPermission))
            ShowSettings(needsPermission ? "permissions" : null);
    }

    private string? FindLegacyConfig()
    {
        IEnumerable<string> extra = [];
        if (OperatingSystem.IsWindows())
            extra = MicMute.Platform.Windows.Shell.WindowsAutostart.FindLegacyInstallDirectories();
        foreach (var candidate in LegacyConfigLocator.FindCandidates(extra))
        {
            if (string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(_paths.ConfigFile), StringComparison.OrdinalIgnoreCase))
                continue;
            return candidate;
        }
        return null;
    }

    private async Task<PlatformServices> CreatePlatformAsync(AppConfig config)
    {
        if (OperatingSystem.IsWindows())
            return MicMute.Platform.Windows.WindowsPlatform.Create(new AvaloniaOsd(), new AvaloniaOverlay());

        if (OperatingSystem.IsMacOS())
            return MicMute.Platform.MacOS.MacPlatform.Create(new AvaloniaOsd(), new AvaloniaOverlay(), () => _state.SoftMutedVolumes);

        var linux = await MicMute.Platform.Linux.LinuxPlatform.CreateAsync(config, new MicMute.Platform.Linux.LinuxPlatform.Options
        {
            Execute = request => _dispatcher.Invoke(() => _service.Execute(request)),
            Status = () => _dispatcher.Invoke(() => _service.GetStatus()),
            CustomOsd = new AvaloniaOsd(),
            X11Overlay = new AvaloniaOverlay(),
        });
        _notifyDBus = linux.DBus.NotifyStatus;
        return linux.Services;
    }

    private void AddWindowsIntegrations(AppConfig config)
    {
        if (!OperatingSystem.IsWindows())
            return;
        if (config.Integrations.Voicemeeter.Enabled && Integrations.Voicemeeter.VoicemeeterRemote.TryCreate(config.Integrations.Voicemeeter.Path) is { } remote)
            _platform.TargetProviders.Add(new Integrations.Voicemeeter.VoicemeeterTargetProvider(remote));
        var helper = Path.Combine(AppContext.BaseDirectory, "MicMute.AuraHelper.exe");
        var aura = new MicMute.Platform.Windows.Shell.AuraSyncLighting(helper);
        if (_platform.Tray is MicMute.Platform.Windows.Shell.Win32Tray tray)
            tray.Resumed += aura.OnResume;
        _platform.Lighting.Insert(0, aura);
    }

    private void OnStatusChanged()
    {
        var status = _service.GetStatus();
        _notifyDBus?.Invoke(status);
        _statusWaiters.ForEach(w => w.TrySetResult(status));
        _statusWaiters.Clear();
        Dispatcher.UIThread.Post(() => StatusChanged?.Invoke());
    }

    private readonly List<TaskCompletionSource<StatusSnapshot>> _statusWaiters = [];

    // ------------------------------------------------------------------ Control channel

    private async IAsyncEnumerable<CommandResponse> HandleCommandAsync(CommandRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        if (request.Verb == "status" && request.Has("watch"))
        {
            var json = request.Has("json");
            var last = string.Empty;
            while (!ct.IsCancellationRequested)
            {
                var status = _dispatcher.Invoke(_service.GetStatus);
                var line = json ? JsonSerializer.Serialize(status, CommandJsonContext.Default.StatusSnapshot) : status.State;
                if (line != last)
                {
                    last = line;
                    yield return new CommandResponse { Output = line, ExitCode = status.State == "muted" ? 1 : status.State == "unmuted" ? 0 : 2 };
                }
                var tcs = new TaskCompletionSource<StatusSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
                _dispatcher.Post(() => _statusWaiters.Add(tcs));
                try
                {
                    await tcs.Task.WaitAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    yield break;
                }
            }
            yield break;
        }

        if (request.Verb == "logs" && request.Has("follow"))
        {
            var queue = System.Threading.Channels.Channel.CreateUnbounded<string>();
            void Sink(LogEntry entry) => queue.Writer.TryWrite(entry.ToString());
            foreach (var entry in Log.Entries.TakeLast(50))
                yield return CommandResponse.Ok(entry.ToString());
            Log.EntryAdded += Sink;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    string line;
                    try
                    {
                        line = await queue.Reader.ReadAsync(ct);
                    }
                    catch (OperationCanceledException)
                    {
                        yield break;
                    }
                    yield return CommandResponse.Ok(line);
                }
            }
            finally
            {
                Log.EntryAdded -= Sink;
            }
            yield break;
        }

        yield return _dispatcher.Invoke(() => _service.Execute(request));
    }

    // ------------------------------------------------------------------ IAppShell

    public void ShowSettings(string? page = null) => Dispatcher.UIThread.Post(() =>
    {
        if (_settings is null)
        {
            var vm = new SettingsViewModel(new SettingsHost(this), _service.Config);
            _settings = new SettingsWindow { DataContext = vm };
            _settings.Closed += (_, _) =>
            {
                vm.Flush();
                vm.Dispose();
                _settings = null;
            };
            _settings.Show();
        }
        if (page is not null && _settings.DataContext is SettingsViewModel model && Enum.TryParse<SettingsPage>(page, ignoreCase: true, out var target))
            model.Page = target;
        _settings.Activate();
    });

    public void ShowAbout(bool checkForUpdates = false) => ShowSettings("about");

    public void ShowLogs() => OpenPath(Path.Combine(_paths.LogDirectory, "micmute.log"));

    public void OpenConfigFile() => OpenPath(_paths.ConfigFile);

    public void OpenHelp() => OpenPath("https://github.com/SaifAqqad/MicMute#readme");

    public void Exit(int exitCode = 0)
    {
        Log.Info(Source, "Exiting");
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
        _control?.Dispose();
        _store.SaveState(_state);
        _platform.Tray?.Dispose();
        foreach (var light in _platform.Lighting)
            light.Dispose();
        Dispatcher.UIThread.Post(() => (_app.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(exitCode));
    }

    public static void OpenPath(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
            else
                Process.Start(OperatingSystem.IsMacOS() ? "open" : "xdg-open", [path])?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Can't open {path}: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------ Updates

    public static async Task<string?> LatestVersionAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MicMute");
        using var doc = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/SaifAqqad/MicMute/releases/latest"));
        return doc.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v');
    }

    private async Task BackgroundUpdateCheckAsync()
    {
        try
        {
            if (await LatestVersionAsync() is { } latest && IsNewer(latest, AppEntry.Version))
                _platform.Notifications?.Notify("MicMute", $"MicMute {latest} is available. Open Settings ▸ About to update.");
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"Update check failed: {ex.Message}");
        }
    }

    public static bool IsNewer(string latest, string current) =>
        Version.TryParse(latest.Split('-')[0], out var a) && Version.TryParse(current.Split('-')[0], out var b) && a > b;

    // ------------------------------------------------------------------ Accessors for SettingsHost

    internal PlatformServices Services => _platform;

    internal MicMuteService Service => _service;

    internal EventLoopDispatcher CoreDispatcher => _dispatcher;

    internal HotkeyEngine Engine => _engine;

    internal AppPaths Paths => _paths;

    internal ConfigStore Store => _store;

    internal App Application => _app;

    internal MigrationReport? TakeMigrationReport()
    {
        var report = _migrationReport;
        _migrationReport = null;
        return report;
    }

    /// <summary>Saves settings and applies them (swapping the Linux hotkey backend if it changed).</summary>
    internal void ApplySettings(AppConfig config)
    {
        _store.Save(config);
        Dispatcher.UIThread.Post(() => _app.ApplyTheme(config.Theme));
        var backendChanged = config.Hotkeys.LinuxBackend != _service.Config.Hotkeys.LinuxBackend;
        _dispatcher.Post(() =>
        {
            if (backendChanged && OperatingSystem.IsLinux())
            {
                _platform.Input.Stop();
                _platform.Input.Dispose();
                _platform.Input = MicMute.Platform.Linux.LinuxPlatform.CreateInputAsync(config.Hotkeys.LinuxBackend).GetAwaiter().GetResult();
                _platform.Input.Start(_engine);
            }
            _service.ApplyConfig(config);
        });
    }
}
