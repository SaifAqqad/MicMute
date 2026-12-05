using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public sealed class OverlayConfig
{
    public bool Enabled { get; set; }

    public OverlayShowWhen ShowWhen { get; set; } = OverlayShowWhen.Always;

    public OverlayTheme Theme { get; set; } = OverlayTheme.Dark;

    /// <summary>Icon size in pixels (the window adds 5 px padding on each side).</summary>
    public int Size { get; set; } = 48;

    public bool UseCustomIcons { get; set; }

    public ActivityIndicatorConfig ActivityIndicator { get; set; } = new();

    /// <summary>
    /// Stay on top of fullscreen games where that costs them performance (GNOME: the game can't be
    /// handed straight to the display). Off hides the overlay while a game is fullscreen.
    /// </summary>
    public bool OverFullscreen { get; set; } = true;

    /// <summary>Positions per display, most recently used first.</summary>
    public List<ScreenPosition> Positions { get; set; } = [];
}