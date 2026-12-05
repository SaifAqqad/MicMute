using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Tests.Fakes;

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