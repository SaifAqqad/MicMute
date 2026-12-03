using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class OsdConfig
{
    public bool Enabled { get; set; }

    public bool ExcludeFullscreen { get; set; }

    /// <summary>Use the desktop's own OSD where one exists (KDE Plasma, GNOME with the extension).</summary>
    public bool UseSystemOsd { get; set; } = true;

    /// <summary>Custom position; null = bottom center of the primary display.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScreenPosition? Position { get; set; }
}
