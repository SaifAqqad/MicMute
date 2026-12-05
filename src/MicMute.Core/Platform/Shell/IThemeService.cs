using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Shell;

public interface IThemeService
{
    /// <summary>Apps use dark mode.</summary>
    bool IsDark { get; }

    /// <summary>The taskbar/menu bar/panel is dark (tray icon color).</summary>
    bool IsSystemDark { get; }

    event Action? Changed;
}