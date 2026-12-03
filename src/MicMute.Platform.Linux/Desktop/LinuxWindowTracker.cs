using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Desktop;

/// <summary>
/// Foreground/visible windows and running processes for linked apps, auto-exit and fullscreen checks.
/// Sources: the GNOME Shell extension or a KWin script (Wayland), EWMH properties (X11), /proc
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
    private X11? _x11;

    public LinuxWindowTracker(MicMuteDBusService dbus) => dbus.DesktopUpdate += OnDesktopUpdate;

    public bool CanTrackForeground => _haveDesktopData || _x11 is not null;

    public event Action<AppInfo?>? ForegroundChanged;

    public async Task StartAsync()
    {
        if (LinuxSession.Desktop == LinuxDesktop.Kde)
            await LoadKWinScriptAsync().ConfigureAwait(false);

        if (LinuxSession.IsX11 && !_haveDesktopData)
        {
            _x11 = X11.TryOpen();
            if (_x11 is not null)
                _x11Poll = new Timer(_ => PollX11(), null, 0, 500);
        }
    }

    public AppInfo? GetForegroundApp()
    {
        lock (_lock)
            return _focused;
    }

    public bool IsForegroundFullscreen()
    {
        lock (_lock)
            return _focusedFullscreen;
    }

    public IReadOnlyList<AppInfo> GetRunningApps(bool includeBackground)
    {
        if (!includeBackground && CanTrackForeground)
        {
            lock (_lock)
                return [.. _visible];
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
                        continue;
                    if (ToApp(w) is { } app)
                        visible.Add(app);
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
            return null;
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
            ForegroundChanged?.Invoke(focused);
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

    // ------------------------------------------------------------------ X11 (EWMH)

    private void PollX11()
    {
        try
        {
            if (_x11 is null)
                return;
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
                    visible.Add(app);
            }
            SetState(focused, fullscreen, visible, fromDesktop: false);
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"X11 poll failed: {ex.Message}");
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
                continue;
            try
            {
                if (uid >= 0 && GetProcessUid(pid) != uid)
                    continue;
                var name = ProcessName(pid);
                if (string.IsNullOrEmpty(name))
                    continue;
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
            return Path.GetFileName(exe.EndsWith(" (deleted)", StringComparison.Ordinal) ? exe[..^10] : exe);
        try
        {
            var cmdline = File.ReadAllBytes($"/proc/{pid}/cmdline");
            var end = Array.IndexOf(cmdline, (byte)0);
            var argv0 = Encoding.UTF8.GetString(cmdline, 0, end < 0 ? cmdline.Length : end);
            if (argv0.Length > 0)
                return Path.GetFileName(argv0);
            return File.ReadAllText($"/proc/{pid}/comm").Trim();
        }
        catch
        {
            return null;
        }
    }

    private static string? ExePath(int pid)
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
                return null;
            foreach (var line in File.ReadLines(path))
            {
                if (line.StartsWith("name=", StringComparison.Ordinal))
                    return line[5..];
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
                return int.Parse(line.Split('\t', StringSplitOptions.RemoveEmptyEntries)[1], System.Globalization.CultureInfo.InvariantCulture);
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

    /// <summary>Minimal Xlib access for EWMH window properties.</summary>
    private sealed unsafe partial class X11 : IDisposable
    {
        private const string Lib = "libX11.so.6";
        private readonly nint _display;
        private readonly nint _root;
        private readonly nint _activeAtom, _clientListAtom, _pidAtom, _stateAtom, _hiddenAtom, _fullscreenAtom, _classAtom;

        private X11(nint display)
        {
            _display = display;
            _root = XDefaultRootWindow(display);
            _activeAtom = XInternAtom(display, "_NET_ACTIVE_WINDOW", 0);
            _clientListAtom = XInternAtom(display, "_NET_CLIENT_LIST", 0);
            _pidAtom = XInternAtom(display, "_NET_WM_PID", 0);
            _stateAtom = XInternAtom(display, "_NET_WM_STATE", 0);
            _hiddenAtom = XInternAtom(display, "_NET_WM_STATE_HIDDEN", 0);
            _fullscreenAtom = XInternAtom(display, "_NET_WM_STATE_FULLSCREEN", 0);
            _classAtom = XInternAtom(display, "WM_CLASS", 0);
        }

        public static X11? TryOpen()
        {
            try
            {
                var display = XOpenDisplay(0);
                return display == 0 ? null : new X11(display);
            }
            catch (DllNotFoundException)
            {
                return null;
            }
        }

        public nint GetActiveWindow() => GetLongs(_root, _activeAtom) is [var w, ..] ? (nint)w : 0;

        public long[] GetClientList() => GetLongs(_root, _clientListAtom);

        public AppInfo? Describe(nint window, out bool fullscreen, out bool hidden)
        {
            var states = GetLongs(window, _stateAtom);
            fullscreen = states.Contains(_fullscreenAtom);
            hidden = states.Contains(_hiddenAtom);
            var pid = GetLongs(window, _pidAtom) is [var p, ..] ? (int)p : 0;
            var wmClass = GetClass(window);
            var name = pid > 0 ? ProcessName(pid) : wmClass;
            return name is null ? null : new AppInfo(name, pid) { AppId = wmClass, Path = pid > 0 ? ExePath(pid) : null };
        }

        private long[] GetLongs(nint window, nint atom)
        {
            if (XGetWindowProperty(_display, window, atom, 0, 4096, 0, 0, out _, out var format, out var count, out _, out var data) != 0 || data == 0)
                return [];
            try
            {
                if (format != 32 || count == 0)
                    return [];
                var result = new long[(int)count];
                for (var i = 0; i < result.Length; i++)
                    result[i] = ((long*)data)[i]; // format-32 data is an array of C longs
                return result;
            }
            finally
            {
                XFree(data);
            }
        }

        private string? GetClass(nint window)
        {
            if (XGetWindowProperty(_display, window, _classAtom, 0, 256, 0, 0, out _, out var format, out var count, out _, out var data) != 0 || data == 0)
                return null;
            try
            {
                if (format != 8 || count == 0)
                    return null;
                var parts = Encoding.UTF8.GetString((byte*)data, (int)count).Split('\0', StringSplitOptions.RemoveEmptyEntries);
                return parts.Length > 1 ? parts[1] : parts.FirstOrDefault();
            }
            finally
            {
                XFree(data);
            }
        }

        public void Dispose() => XCloseDisplay(_display);

        [LibraryImport(Lib)] private static partial nint XOpenDisplay(nint name);
        [LibraryImport(Lib)] private static partial int XCloseDisplay(nint display);
        [LibraryImport(Lib)] private static partial nint XDefaultRootWindow(nint display);
        [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] private static partial nint XInternAtom(nint display, string name, int onlyIfExists);
        [LibraryImport(Lib)] private static partial int XFree(nint data);

        [LibraryImport(Lib)]
        private static partial int XGetWindowProperty(nint display, nint window, nint property, nint offset, nint length, int delete, nint reqType,
            out nint actualType, out int actualFormat, out nuint itemCount, out nuint bytesAfter, out nint data);
    }
}
