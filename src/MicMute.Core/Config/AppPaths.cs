namespace MicMute.Core.Config;

/// <summary>Per-platform locations for config, state, logs, custom assets and the control socket.</summary>
public sealed class AppPaths
{
    public const string AppName = "MicMute";
    public const string AppId = "io.github.SaifAqqad.MicMute";
    public const string WindowsAppId = "SaifAqqad.MicMute";
    public const string ConfigFileName = "config.json";

    public required string ConfigFile { get; init; }

    public required string ConfigDirectory { get; init; }

    public required string StateFile { get; init; }

    public required string LogDirectory { get; init; }

    public required string RuntimeDirectory { get; init; }

    /// <summary>True when config.json lives next to the executable (Scoop / standalone exe).</summary>
    public bool IsPortable { get; init; }

    public string SoundsDirectory => Path.Combine(ConfigDirectory, "sounds");

    public string IconsDirectory => Path.Combine(ConfigDirectory, "icons");

    /// <summary>Unix socket path (macOS/Linux) for single-instance control.</summary>
    public string ControlSocket => Path.Combine(RuntimeDirectory, "control.sock");

    /// <summary>Named pipe (Windows) for single-instance control.</summary>
    public static string ControlPipeName => WindowsAppId;

    /// <summary>Folders searched for custom sounds/icons (config dir first, then the exe dir like v1).</summary>
    public IEnumerable<string> AssetSearchDirectories
    {
        get
        {
            yield return SoundsDirectory;
            yield return IconsDirectory;
            yield return ConfigDirectory;
            if (OperatingSystem.IsWindows())
            {
                yield return AppContext.BaseDirectory;
            }
        }
    }

    public static AppPaths Resolve(string? configOverride = null)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var portableDir = PortableRoot(AppContext.BaseDirectory);
            var portable = configOverride is null
                && (File.Exists(Path.Combine(portableDir, ConfigFileName)) || File.Exists(Path.Combine(portableDir, "portable")));
            var configDir = configOverride is not null
                ? Path.GetDirectoryName(Path.GetFullPath(configOverride))!
                : portable ? portableDir : Path.Combine(appData, AppName);
            return new AppPaths
            {
                ConfigDirectory = configDir,
                ConfigFile = configOverride is not null ? Path.GetFullPath(configOverride) : Path.Combine(configDir, ConfigFileName),
                StateFile = Path.Combine(portable ? configDir : Path.Combine(localAppData, AppName), "state.json"),
                LogDirectory = Path.Combine(portable ? configDir : Path.Combine(localAppData, AppName), "logs"),
                RuntimeDirectory = Path.Combine(localAppData, AppName),
                IsPortable = portable,
            };
        }

        if (OperatingSystem.IsMacOS())
        {
            var support = Path.Combine(home, "Library", "Application Support", AppName);
            var configDir = configOverride is not null ? Path.GetDirectoryName(Path.GetFullPath(configOverride))! : support;
            return new AppPaths
            {
                ConfigDirectory = configDir,
                ConfigFile = configOverride is not null ? Path.GetFullPath(configOverride) : Path.Combine(configDir, ConfigFileName),
                StateFile = Path.Combine(support, "state.json"),
                LogDirectory = Path.Combine(home, "Library", "Logs", AppName),
                RuntimeDirectory = support,
            };
        }

        // Linux / other Unix: XDG Base Directory spec.
        static string Xdg(string variable, string fallback)
        {
            var value = Environment.GetEnvironmentVariable(variable);
            return string.IsNullOrEmpty(value) || !Path.IsPathRooted(value) ? fallback : value;
        }

        var configHome = Xdg("XDG_CONFIG_HOME", Path.Combine(home, ".config"));
        var stateHome = Xdg("XDG_STATE_HOME", Path.Combine(home, ".local", "state"));
        var runtime = Xdg("XDG_RUNTIME_DIR", Path.Combine(Path.GetTempPath(), $"micmute-{Environment.UserName}"));
        var linuxConfigDir = configOverride is not null
            ? Path.GetDirectoryName(Path.GetFullPath(configOverride))!
            : Path.Combine(configHome, "micmute");
        return new AppPaths
        {
            ConfigDirectory = linuxConfigDir,
            ConfigFile = configOverride is not null ? Path.GetFullPath(configOverride) : Path.Combine(linuxConfigDir, ConfigFileName),
            StateFile = Path.Combine(stateHome, "micmute", "state.json"),
            LogDirectory = Path.Combine(stateHome, "micmute", "logs"),
            RuntimeDirectory = Path.Combine(runtime, "micmute"),
        };
    }

    /// <summary>Creates a set of paths rooted in one directory (tests, --config in a custom folder).</summary>
    public static AppPaths InDirectory(string directory, bool portable = false) => new()
    {
        IsPortable = portable,
        ConfigDirectory = directory,
        ConfigFile = Path.Combine(directory, ConfigFileName),
        StateFile = Path.Combine(directory, "state.json"),
        LogDirectory = Path.Combine(directory, "logs"),
        RuntimeDirectory = directory,
    };

    /// <summary>
    /// The folder a portable install keeps its config in. Velopack runs the app from a
    /// <c>current</c> folder that each update replaces, so the config lives one level up, next to Update.exe.
    /// </summary>
    private static string PortableRoot(string exeDir)
    {
        var dir = Path.TrimEndingDirectorySeparator(exeDir);
        var parent = Path.GetDirectoryName(dir);
        return Path.GetFileName(dir).Equals("current", StringComparison.OrdinalIgnoreCase)
            && parent is not null && File.Exists(Path.Combine(parent, "Update.exe"))
            ? parent
            : exeDir;
    }
}