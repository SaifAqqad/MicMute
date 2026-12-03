using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class IntegrationsConfig
{
    public VoicemeeterConfig Voicemeeter { get; set; } = new();

    public OpenRgbConfig OpenRgb { get; set; } = new();
}
