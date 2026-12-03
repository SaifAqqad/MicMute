using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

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

    /// <summary>Positions per display, most recently used first.</summary>
    public List<ScreenPosition> Positions { get; set; } = [];
}
