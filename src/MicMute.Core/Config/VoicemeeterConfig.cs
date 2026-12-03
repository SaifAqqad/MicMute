using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class VoicemeeterConfig
{
    public bool Enabled { get; set; }

    /// <summary>Folder containing VoicemeeterRemote64.dll; null = detect from the registry.</summary>
    public string? Path { get; set; }

    /// <summary>Include Voicemeeter strips/buses in "All Microphones" (v1 issue #105).</summary>
    public bool IncludeInAllMicrophones { get; set; }
}
