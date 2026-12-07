using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public sealed class ProfileConfig
{
    public string Name { get; set; } = "Default";

    public List<MicrophoneConfig> Microphones { get; set; } = [];

    public List<ActionConfig> Actions { get; set; } = [];

    /// <summary>Lock the microphone volume to this percentage (1-100); null = off.</summary>
    public int? VolumeLock { get; set; }

    public SoundFeedbackConfig Sound { get; set; } = new();

    public OsdConfig Osd { get; set; } = new();

    public OverlayConfig Overlay { get; set; } = new();

    /// <summary>Mute after this many milliseconds without physical input; 0 = off.</summary>
    public long AfkTimeoutMs { get; set; }

    /// <summary>
    /// Read only to upgrade earlier configs, which had one release delay per profile. <see cref="Normalize"/>
    /// copies it to every microphone (<see cref="MicrophoneConfig.ReleaseDelayMs"/>) and clears it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PttDelayMs { get; set; }

    /// <summary>Switch to this profile while one of these apps is running/visible.</summary>
    public List<AppMatcher> LinkedApps { get; set; } = [];

    /// <summary>Only visible (not minimized/hidden) windows activate the linked profile.</summary>
    public bool LinkedAppsForegroundOnly { get; set; } = true;

    /// <summary>Exit MicMute when one of these apps comes to the foreground (anti-cheat workaround).</summary>
    public List<AppMatcher> AutoExitApps { get; set; } = [];

    /// <summary>Stop listening for hotkeys while one of these apps is in the foreground.</summary>
    public List<AppMatcher> PauseHotkeysApps { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    public static ProfileConfig CreateDefault(string name) => new()
    {
        Name = name,
        Microphones = [new MicrophoneConfig()],
    };

    public void Normalize()
    {
        if (Microphones.Count == 0)
        {
            Microphones.Add(new MicrophoneConfig());
        }

        foreach (var microphone in Microphones)
        {
            if (PttDelayMs is { } delay)
            {
                microphone.ReleaseDelayMs = delay;
            }

            microphone.Normalize();
        }

        PttDelayMs = null;

        for (var i = 0; i < Actions.Count; i++)
        {
            if (Actions[i] is PowershellActionConfig powershell)
            {
                Actions[i] = powershell.ToShellAction();
            }
        }

        if (VolumeLock is <= 0)
        {
            VolumeLock = null;
        }

        if (VolumeLock > 100)
        {
            VolumeLock = 100;
        }

        AfkTimeoutMs = Math.Max(0, AfkTimeoutMs);
        Overlay.Size = Math.Clamp(Overlay.Size, 16, 512);
        Overlay.ActivityIndicator.Threshold = Math.Clamp(Overlay.ActivityIndicator.Threshold, 0, 100);
        Sound.Volume = Math.Clamp(Sound.Volume, 0, 100);
    }
}