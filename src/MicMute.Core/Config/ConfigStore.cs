using System.Text;
using System.Text.Json;
using MicMute.Core.Diagnostics;

namespace MicMute.Core.Config;

public enum ConfigLoadStatus
{
    /// <summary>An existing v2 config was loaded.</summary>
    Loaded,

    /// <summary>No config existed; a default one was created (first run).</summary>
    Created,

    /// <summary>A MicMute 1.x config was converted; see <see cref="ConfigLoadResult.Migration"/>.</summary>
    Migrated,

    /// <summary>The file couldn't be parsed; defaults are in use and the file was left untouched.</summary>
    Failed,
}

public sealed record ConfigLoadResult(AppConfig Config, ConfigLoadStatus Status, string? Error = null, object? Migration = null);

/// <summary>
/// Converts a legacy (MicMute 1.x) config document into a v2 config. Implemented by the migration layer.
/// </summary>
public interface ILegacyConfigImporter
{
    /// <summary>True when the text/file looks like a MicMute 1.x config (JSON without SchemaVersion, or INI).</summary>
    bool IsLegacy(string text, string path);

    /// <returns>The converted config plus a report object describing what changed.</returns>
    (AppConfig Config, object Report) Import(string text, string path);
}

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
            return MigrateLegacy(text, path);

        try
        {
            var config = Deserialize(text);
            config.Normalize();
            Log.Info(Source, $"Loaded {path} ({config.Profiles.Count} profiles)");
            lock (_lock)
                _lastWrittenText = text;
            return new ConfigLoadResult(config, ConfigLoadStatus.Loaded);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            Log.Error(Source, $"Can't parse {path}", ex);
            return new ConfigLoadResult(AppConfig.CreateDefault(), ConfigLoadStatus.Failed, ex.Message);
        }
    }

    /// <summary>Imports a MicMute 1.x config from an arbitrary file (first-run wizard "Import…").</summary>
    public ConfigLoadResult ImportLegacy(string legacyPath)
    {
        if (_legacyImporter is null)
            throw new InvalidOperationException("No legacy importer configured.");
        var text = File.ReadAllText(legacyPath);
        return MigrateLegacy(text, legacyPath);
    }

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
                File.Copy(legacyPath, backup);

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
                return;
            AtomicWrite(Paths.ConfigFile, text);
            _lastWrittenText = text;
        }
    }

    public AppState LoadState()
    {
        try
        {
            if (File.Exists(Paths.StateFile))
                return JsonSerializer.Deserialize(File.ReadAllText(Paths.StateFile), ConfigJsonContext.Default.AppState) ?? new AppState();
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
            return;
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
                return;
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
