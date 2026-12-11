using MicMute.Core.Diagnostics;
using System.Text;
using System.Text.Json;

namespace MicMute.Core.Config;

/// <summary>Loads, saves (atomically) and watches config.json.</summary>
public sealed class ConfigStore : IDisposable
{
    private const string Source = "Config";
    private readonly Lock _lock = new();
    private readonly ILegacyConfigImporter? _legacyImporter;
    private FileSystemWatcher? _watcher;
    private string? _lastWrittenText;
    private Timer? _watchDebounce;

    public ConfigStore(AppPaths paths, ILegacyConfigImporter? legacyImporter = null)
    {
        Paths = paths;
        _legacyImporter = legacyImporter;
    }

    public AppPaths Paths { get; }

    /// <summary>Raised (on a thread-pool thread) when config.json is changed by something other than this store.</summary>
    public event Action? ExternalChange;

    public ConfigLoadResult Load()
    {
        var path = Paths.ConfigFile;
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
        {
            var created = AppConfig.CreateDefault();
            Save(created);
            Log.Info(Source, $"Created default config at {path}");
            return new ConfigLoadResult(created, ConfigLoadStatus.Created);
        }

        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            Log.Error(Source, $"Can't read {path}", ex);
            return new ConfigLoadResult(AppConfig.CreateDefault(), ConfigLoadStatus.Failed, ex.Message);
        }

        if (_legacyImporter is not null && _legacyImporter.IsLegacy(text, path))
        {
            return MigrateLegacy(text, path);
        }

        try
        {
            var config = Deserialize(text);
            config.Normalize();
            Log.Info(Source, $"Loaded {path} ({config.Profiles.Count} profiles)");
            lock (_lock)
            {
                _lastWrittenText = text;
            }

            return new ConfigLoadResult(config, ConfigLoadStatus.Loaded);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            Log.Error(Source, $"Can't parse {path}", ex);
            KeepUnreadable(path);
            return new ConfigLoadResult(AppConfig.CreateDefault(), ConfigLoadStatus.Failed, ex.Message);
        }
    }

    /// <summary>
    /// Copies a config that can't be read aside: the app runs on defaults, and its next save (a
    /// dragged overlay, a changed setting) would replace the user's settings with them.
    /// </summary>
    private static void KeepUnreadable(string path)
    {
        var copy = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, $"config.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        try
        {
            File.Copy(path, copy, overwrite: false);
            Log.Warn(Source, $"Kept a copy of the unreadable config at {copy}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn(Source, $"Can't keep a copy of the unreadable config: {ex.Message}");
        }
    }

    /// <summary>
    /// Imports a MicMute 1.x config from an arbitrary file (the setup's "Import…"). A file that isn't
    /// one fails without touching the current config.
    /// </summary>
    public ConfigLoadResult ImportLegacy(string legacyPath)
    {
        if (_legacyImporter is null)
        {
            throw new InvalidOperationException("No legacy importer configured.");
        }

        string text;
        try
        {
            text = File.ReadAllText(legacyPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn(Source, $"Can't read {legacyPath}: {ex.Message}");
            return new ConfigLoadResult(AppConfig.CreateDefault(), ConfigLoadStatus.Failed, ex.Message);
        }

        if (!_legacyImporter.IsLegacy(text, legacyPath))
        {
            Log.Warn(Source, $"{legacyPath} isn't a MicMute 1.x config");
            return new ConfigLoadResult(AppConfig.CreateDefault(), ConfigLoadStatus.Failed, NotLegacyError);
        }

        return MigrateLegacy(text, legacyPath);
    }

    /// <summary>The error of <see cref="ImportLegacy"/> for a file that isn't a MicMute 1.x config.</summary>
    public const string NotLegacyError = "Not a MicMute 1.x config";

    private ConfigLoadResult MigrateLegacy(string text, string legacyPath)
    {
        try
        {
            var (config, report) = _legacyImporter!.Import(text, legacyPath);
            config.Normalize();

            // Back up the original once; never overwrite an existing backup.
            var backup = Path.Combine(Paths.ConfigDirectory, "config.v1.backup" + Path.GetExtension(legacyPath));
            Directory.CreateDirectory(Paths.ConfigDirectory);
            if (!File.Exists(backup))
            {
                File.Copy(legacyPath, backup);
            }

            Save(config);
            Log.Info(Source, $"Migrated MicMute 1.x config from {legacyPath} (backup: {backup})");
            return new ConfigLoadResult(config, ConfigLoadStatus.Migrated, Migration: report);
        }
        catch (Exception ex)
        {
            Log.Error(Source, $"Migration of {legacyPath} failed", ex);
            return new ConfigLoadResult(AppConfig.CreateDefault(), ConfigLoadStatus.Failed, ex.Message);
        }
    }

    public static AppConfig Deserialize(string json) =>
        JsonSerializer.Deserialize(json, ConfigJsonContext.Default.AppConfig)
        ?? throw new JsonException("config.json is empty");

    public static string Serialize(AppConfig config) =>
        JsonSerializer.Serialize(config, ConfigJsonContext.Default.AppConfig);

    /// <summary>Writes the config atomically (temp file + rename).</summary>
    public void Save(AppConfig config)
    {
        var text = Serialize(config);
        lock (_lock)
        {
            if (text == _lastWrittenText && File.Exists(Paths.ConfigFile))
            {
                return;
            }

            AtomicWrite(Paths.ConfigFile, text);
            _lastWrittenText = text;
        }
    }

    public AppState LoadState()
    {
        try
        {
            if (File.Exists(Paths.StateFile))
            {
                return JsonSerializer.Deserialize(File.ReadAllText(Paths.StateFile), ConfigJsonContext.Default.AppState) ?? new AppState();
            }
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Ignoring unreadable state file: {ex.Message}");
        }
        return new AppState();
    }

    public void SaveState(AppState state)
    {
        try
        {
            AtomicWrite(Paths.StateFile, JsonSerializer.Serialize(state, ConfigJsonContext.Default.AppState));
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Can't save state: {ex.Message}");
        }
    }

    public static void AtomicWrite(string path, string text)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(path)}.{Environment.ProcessId}.tmp");
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Starts watching config.json for external edits (replaces v1's 3-second polling).</summary>
    public void StartWatching()
    {
        if (_watcher is not null)
        {
            return;
        }

        Directory.CreateDirectory(Paths.ConfigDirectory);
        _watchDebounce = new Timer(_ => CheckExternalChange(), null, Timeout.Infinite, Timeout.Infinite);
        _watcher = new FileSystemWatcher(Paths.ConfigDirectory, Path.GetFileName(Paths.ConfigFile))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Renamed += OnFileEvent;
        _watcher.EnableRaisingEvents = true;
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e) => _watchDebounce?.Change(300, Timeout.Infinite);

    private void CheckExternalChange()
    {
        string text;
        try
        {
            text = File.ReadAllText(Paths.ConfigFile);
        }
        catch (IOException)
        {
            _watchDebounce?.Change(300, Timeout.Infinite); // still being written
            return;
        }

        lock (_lock)
        {
            if (text == _lastWrittenText)
            {
                return;
            }

            _lastWrittenText = text;
        }
        Log.Info(Source, "Detected external changes to the config file");
        ExternalChange?.Invoke();
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _watchDebounce?.Dispose();
    }
}