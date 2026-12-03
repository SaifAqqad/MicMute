using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class SoundFeedbackConfig
{
    public bool Enabled { get; set; }

    /// <summary>Output device name (substring match); null = system default.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Device { get; set; }

    public bool UseCustomSounds { get; set; }

    public int Volume { get; set; } = 100;
}
