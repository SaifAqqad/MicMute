using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Shell;

public interface IWindowTracker : IDisposable
{
    bool CanTrackForeground { get; }

    /// <summary>Raised (any thread) when the foreground app changes.</summary>
    event Action<AppInfo?>? ForegroundChanged;

    AppInfo? GetForegroundApp();

    /// <summary>Apps with a visible, non-minimized window (or every process when <paramref name="includeBackground"/>).</summary>
    IReadOnlyList<AppInfo> GetRunningApps(bool includeBackground);

    bool IsForegroundFullscreen();
}