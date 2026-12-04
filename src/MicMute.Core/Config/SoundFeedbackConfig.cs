using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public sealed class SoundFeedbackConfig
{
    public bool Enabled { get; set; }

    /// <summary>Output device name (substring match); null = system default.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Device { get; set; }

    public bool UseCustomSounds { get; set; }

    /// <summary>Whether to play the mute/unmute or the push-to-talk sounds.</summary>
    public SoundStyle Style { get; set; }

    public int Volume { get; set; } = 100;
}