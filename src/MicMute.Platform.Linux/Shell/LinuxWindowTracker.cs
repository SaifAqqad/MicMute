using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.DBus;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>
/// Foreground/visible windows and running processes for linked apps, auto-exit and fullscreen checks.
/// Sources: the GNOME Shell extension or a KWin script (Wayland), EWMH properties (X11Windows), /proc
/// (background processes, everywhere).
/// </summary>
public sealed partial class LinuxWindowTracker : IWindowTracker
{
    private const string Source = "Windows";
    private const string KWinPlugin = "micmute-window-tracker";

    private readonly Lock _lock = new();
    private AppInfo? _focused;
    private bool _focusedFullscreen;
    private List<AppInfo> _visible = [];
    private bool _haveDesktopData;
    private Timer? _x11Poll;
    private X11Windows? _x11;

    public LinuxWindowTracker(MicMuteDBusService dbus) => dbus.DesktopUpdate += OnDesktopUpdate;

    public bool CanTrackForeground => _haveDesktopData || _x11 is not null;

    public event Action<AppInfo?>? ForegroundChanged;

    public async Task StartAsync()
    {
        if (LinuxSession.Desktop == LinuxDesktop.Kde)
        {
            await LoadKWinScriptAsync().ConfigureAwait(false);
        }

        if (LinuxSession.IsX11 && !_haveDesktopData)
        {
            _x11 = X11Windows.TryOpen();
            if (_x11 is not null)
            {
                _x11Poll = new Timer(_ => PollX11(), null, 0, 500);
            }
        }
    }

    public AppInfo? GetForegroundApp()
    {
        lock (_lock)
        {
            return _focused;
        }
    }

    public bool IsForegroundFullscreen()
    {
        lock (_lock)
        {
            return _focusedFullscreen;
        }
    }

    public IReadOnlyList<AppInfo> GetRunningApps(bool includeBackground)
    {
        if (!includeBackground && CanTrackForeground)
        {
            lock (_lock)
            {
                return [.. _visible];
            }
        }
        // No window information (e.g. GNOME without the extension): fall back to running processes.
        return GetProcesses();
    }

    // ------------------------------------------------------------------ Desktop data (KWin script / GNOME extension)

    private void OnDesktopUpdate(JsonDocument doc)
    {
        using (doc)
        {
            var root = doc.RootElement;
            AppInfo? focused = null;
            var fullscreen = false;
            if (root.TryGetProperty("focused", out var f) && f.ValueKind == JsonValueKind.Object)
            {
                focused = ToApp(f);
                fullscreen = f.TryGetProperty("fullscreen", out var fs) && fs.ValueKind == JsonValueKind.True;
            }

            var visible = new List<AppInfo>();
            if (root.TryGetProperty("windows", out var windows) && windows.ValueKind == JsonValueKind.Array)
            {
                foreach (var w in windows.EnumerateArray())
                {
                    if (w.TryGetProperty("minimized", out var min) && min.ValueKind == JsonValueKind.True)
                    {
                        continue;
                    }

                    if (ToApp(w) is { } app)
                    {
                        visible.Add(app);
                    }
                }
            }

            SetState(focused, fullscreen, visible, fromDesktop: true);
        }
    }

    private static AppInfo? ToApp(JsonElement e)
    {
        var pid = e.TryGetProperty("pid", out var p) && p.TryGetInt32(out var value) ? value : 0;
        var appId = e.TryGetProperty("appId", out var a) ? a.GetString() : null;
        var wmClass = e.TryGetProperty("wmClass", out var c) ? c.GetString() : null;
        var name = pid > 0 ? ProcessName(pid) : null;
        name ??= !string.IsNullOrEmpty(wmClass) ? wmClass : appId;
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        return new AppInfo(name, pid)
        {
            AppId = !string.IsNullOrEmpty(appId) ? appId : wmClass,
            Title = e.TryGetProperty("title", out var t) ? t.GetString() : null,
            Path = pid > 0 ? ExePath(pid) : null,
        };
    }

    private void SetState(AppInfo? focused, bool fullscreen, List<AppInfo> visible, bool fromDesktop)
    {
        bool changed;
        lock (_lock)
        {
            if (fromDesktop && !_haveDesktopData)
            {
                _haveDesktopData = true;
                _x11Poll?.Dispose();
                _x11Poll = null;
            }
            changed = focused?.ProcessId != _focused?.ProcessId || focused?.ProcessName != _focused?.ProcessName;
            _focused = focused;
            _focusedFullscreen = fullscreen;
            _visible = visible;
        }
        if (changed)
        {
            ForegroundChanged?.Invoke(focused);
        }
    }

    private async Task LoadKWinScriptAsync()
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), $"micmute-kwin-{Environment.UserName}.js");
            await File.WriteAllTextAsync(path, KWinScript).ConfigureAwait(false);
            try
            {
                await Bus.CallAsync("org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting", "unloadScript", "s",
                    (ref MessageWriter w) => w.WriteString(KWinPlugin)).ConfigureAwait(false);
            }
            catch
            {
                // not loaded yet
            }
            var id = await Bus.CallAsync("org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting", "loadScript", "ss",
                (ref MessageWriter w) =>
                {
                    w.WriteString(path);
                    w.WriteString(KWinPlugin);
                }, m => m.GetBodyReader().ReadInt32()).ConfigureAwait(false);
            try
            {
                await Bus.CallAsync("org.kde.KWin", $"/Scripting/Script{id}", "org.kde.kwin.Script", "run").ConfigureAwait(false);
            }
            catch
            {
                await Bus.CallAsync("org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting", "start").ConfigureAwait(false);
            }
            Log.Info(Source, "Loaded the KWin window tracker script");
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Couldn't load the KWin script: {ex.Message}");
        }
    }

    private const string KWinScript = """
        // MicMute window tracker: reports the focused window and visible windows to MicMute over DBus.
        function info(w) {
            return { pid: w.pid, appId: String(w.desktopFileName || ""), wmClass: String(w.resourceClass || ""),
                     title: String(w.caption || ""), minimized: !!w.minimized, fullscreen: !!w.fullScreen };
        }
        function all() { return workspace.windowList ? workspace.windowList() : workspace.clientList(); }
        function send() {
            var active = workspace.activeWindow || workspace.activeClient;
            var list = [];
            var ws = all();
            for (var i = 0; i < ws.length; i++) { if (ws[i].normalWindow) list.push(info(ws[i])); }
            callDBus("io.github.SaifAqqad.MicMute", "/io/github/SaifAqqad/MicMute", "io.github.SaifAqqad.MicMute.Desktop",
                     "DesktopUpdate", JSON.stringify({ focused: active ? info(active) : null, windows: list }));
        }
        function watch(w) {
            if (w.minimizedChanged) w.minimizedChanged.connect(send);
            if (w.fullScreenChanged) w.fullScreenChanged.connect(send);
        }
        (workspace.windowActivated || workspace.clientActivated).connect(send);
        (workspace.windowAdded || workspace.clientAdded).connect(function (w) { watch(w); send(); });
        (workspace.windowRemoved || workspace.clientRemoved).connect(send);
        var existing = all();
        for (var i = 0; i < existing.length; i++) watch(existing[i]);
        send();
        """;

    // ------------------------------------------------------------------ X11Windows (EWMH)

    private void PollX11()
    {
        try
        {
            if (_x11 is null)
            {
                return;
            }

            var active = _x11.GetActiveWindow();
            AppInfo? focused = null;
            var fullscreen = false;
            if (active != 0)
            {
                focused = _x11.Describe(active, out fullscreen, out _);
            }
            var visible = new List<AppInfo>();
            foreach (var window in _x11.GetClientList())
            {
                var app = _x11.Describe((nint)window, out _, out var hidden);
                if (app is not null && !hidden)
                {
                    visible.Add(app);
                }
            }
            SetState(focused, fullscreen, visible, fromDesktop: false);
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"X11Windows poll failed: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------ /proc

    public static IReadOnlyList<AppInfo> GetProcesses()
    {
        var result = new List<AppInfo>();
        var uid = GetUid();
        foreach (var dir in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(dir), out var pid))
            {
                continue;
            }

            try
            {
                if (uid >= 0 && GetProcessUid(pid) != uid)
                {
                    continue;
                }

                var name = ProcessName(pid);
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                result.Add(new AppInfo(name, pid) { Path = ExePath(pid), AppId = FlatpakId(pid) });
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        return result;
    }

    /// <summary>Executable name (from the exe link, else argv[0], else comm, which is cut to 15 chars).</summary>
    public static string? ProcessName(int pid)
    {
        if (ExePath(pid) is { } exe)
        {
            return Path.GetFileName(exe.EndsWith(" (deleted)", StringComparison.Ordinal) ? exe[..^10] : exe);
        }

        try
        {
            var cmdline = File.ReadAllBytes($"/proc/{pid}/cmdline");
            var end = Array.IndexOf(cmdline, (byte)0);
            var argv0 = Encoding.UTF8.GetString(cmdline, 0, end < 0 ? cmdline.Length : end);
            if (argv0.Length > 0)
            {
                return Path.GetFileName(argv0);
            }

            return File.ReadAllText($"/proc/{pid}/comm").Trim();
        }
        catch
        {
            return null;
        }
    }

    internal static string? ExePath(int pid)
    {
        try
        {
            return new FileInfo($"/proc/{pid}/exe").LinkTarget;
        }
        catch
        {
            return null;
        }
    }

    private static string? FlatpakId(int pid)
    {
        try
        {
            var path = $"/proc/{pid}/root/.flatpak-info";
            if (!File.Exists(path))
            {
                return null;
            }

            foreach (var line in File.ReadLines(path))
            {
                if (line.StartsWith("name=", StringComparison.Ordinal))
                {
                    return line[5..];
                }
            }
        }
        catch
        {
        }
        return null;
    }

    private static int GetProcessUid(int pid)
    {
        foreach (var line in File.ReadLines($"/proc/{pid}/status"))
        {
            if (line.StartsWith("Uid:", StringComparison.Ordinal))
            {
                return int.Parse(line.Split('\t', StringSplitOptions.RemoveEmptyEntries)[1], System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        return -1;
    }

    [LibraryImport("libc", EntryPoint = "getuid")]
    private static partial int GetUid();

    public void Dispose()
    {
        _x11Poll?.Dispose();
        _x11?.Dispose();
    }
}