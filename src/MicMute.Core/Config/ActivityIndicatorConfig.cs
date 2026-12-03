using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class ActivityIndicatorConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>Level (0-100) at which the microphone counts as active.</summary>
    public int Threshold { get; set; } = 20;
}
