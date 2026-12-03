using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeInput : IInputBackend
{
    public HotkeyEngine? Engine { get; private set; }

    public string Name => "Fake";

    public InputCapabilities Capabilities => InputCapabilities.All;

    public InputBackendStatus Status => InputBackendStatus.Running;

    public string? StatusMessage => null;

    public event Action? StatusChanged;

    public void Start(HotkeyEngine engine) => Engine = engine;

    public void Stop() => Engine = null;

    public void Press(params Key[] keys)
    {
        foreach (var key in keys)
            Engine!.Process(new InputEvent(key, true));
        foreach (var key in keys.Reverse())
            Engine!.Process(new InputEvent(key, false));
    }

    public void Down(Key key) => Engine!.Process(new InputEvent(key, true));

    public void Up(Key key) => Engine!.Process(new InputEvent(key, false));

    public void Dispose() => StatusChanged?.Invoke();
}

public sealed class FakeTray : ITrayService
{
    public TrayState? Last { get; private set; }

    public bool IsAvailable => true;

    public event Action<string, bool>? ItemInvoked;

    public event Action? Activated;

    public void Update(TrayState state) => Last = state;

    public void Invoke(string id, bool alternate = false) => ItemInvoked?.Invoke(id, alternate);

    public void Click() => Activated?.Invoke();

    public TrayMenuItem? Find(string id) => Flatten(Last?.Menu ?? []).FirstOrDefault(i => i.Id == id);

    private static IEnumerable<TrayMenuItem> Flatten(IEnumerable<TrayMenuItem> items) =>
        items.SelectMany(i => new[] { i }.Concat(Flatten(i.Children ?? [])));

    public void Dispose()
    {
    }
}

public sealed class FakeOsd : IOsdService
{
    public List<OsdRequest> Shown { get; } = [];

    public bool HasSystemOsd => false;

    public void Show(OsdRequest request) => Shown.Add(request);

    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme) => Task.FromResult<ScreenPosition?>(null);

    public void Dispose()
    {
    }
}

public sealed class FakeSound : ISoundPlayer
{
    public List<SoundKind> Played { get; } = [];

    public void Play(SoundKind kind, string? customFile, string? device, int volume) => Played.Add(kind);

    public void Prepare(string? device)
    {
    }

    public void Dispose()
    {
    }
}

public sealed class FakeWindows : IWindowTracker
{
    public List<AppInfo> Visible { get; } = [];

    public List<AppInfo> Background { get; } = [];

    public AppInfo? Foreground { get; set; }

    public bool Fullscreen { get; set; }

    public bool CanTrackForeground => true;

    public event Action<AppInfo?>? ForegroundChanged;

    public void Focus(AppInfo? app)
    {
        Foreground = app;
        ForegroundChanged?.Invoke(app);
    }

    public AppInfo? GetForegroundApp() => Foreground;

    public IReadOnlyList<AppInfo> GetRunningApps(bool includeBackground) => includeBackground ? [.. Visible, .. Background] : Visible;

    public bool IsForegroundFullscreen() => Fullscreen;

    public void Dispose()
    {
    }
}

public sealed class FakeIdle : IIdleService
{
    public TimeSpan Idle { get; set; }

    public TimeSpan? GetIdleTime() => Idle;
}

public sealed class FakeShell : IAppShell
{
    public List<string> Calls { get; } = [];

    public void ShowSettings(string? page = null) => Calls.Add($"settings:{page}");

    public void ShowAbout(bool checkForUpdates = false) => Calls.Add($"about:{checkForUpdates}");

    public void ShowLogs() => Calls.Add("logs");

    public void OpenConfigFile() => Calls.Add("config");

    public void OpenHelp() => Calls.Add("help");

    public void Exit(int exitCode = 0) => Calls.Add($"exit:{exitCode}");
}
