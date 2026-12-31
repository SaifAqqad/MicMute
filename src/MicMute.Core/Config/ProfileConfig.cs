using MicMute.Core.Hotkeys;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public sealed class ProfileConfig
{
    [AllowNull]
    public string Name { get; set; } = "Default";

    public List<MicrophoneConfig> Microphones { get; set; } = [];

    public List<ActionConfig> Actions { get; set; } = [];

    /// <summary>Lock the microphone volume to this percentage (1-100); null = off.</summary>
    public int? VolumeLock { get; set; }

    public SoundFeedbackConfig Sound { get; set; } = new();

    public OsdConfig Osd { get; set; } = new();

    public OverlayConfig Overlay { get; set; } = new();

    /// <summary>Mute after this many milliseconds of being away (see <see cref="AfkTrigger"/>); 0 = off.</summary>
    public long AfkTimeoutMs { get; set; }

    /// <summary>What counts as being away for <see cref="AfkTimeoutMs"/>.</summary>
    public AfkTrigger AfkTrigger { get; set; } = AfkTrigger.NoInput;

    /// <summary>Microphone level (0-100) below which it counts as silent for <see cref="AfkTrigger.Silence"/>.</summary>
    public int AfkSilenceThreshold { get; set; } = 20;

    /// <summary>Count the last seconds down on the overlay before muting.</summary>
    public bool AfkCountdown { get; set; } = true;

    /// <summary>
    /// Read only to upgrade earlier configs, which had one release delay per profile. <see cref="Normalize"/>
    /// copies it to every microphone (<see cref="MicrophoneConfig.ReleaseDelayMs"/>) and clears it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PttDelayMs { get; set; }

    /// <summary>Switch to this profile while one of these apps is running/visible.</summary>
    public List<AppMatcher> LinkedApps { get; set; } = [];

    /// <summary>Switch to this profile while one of these game controllers is connected.</summary>
    public List<GamepadMatcher> LinkedGamepads { get; set; } = [];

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

    /// <summary>
    /// The microphones the profile controls, each with every entry that names it: several entries
    /// for one microphone give it several hotkeys. "All Microphones" replaces every other
    /// microphone (v1), so when it's there it's the only one.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<MicrophoneConfig>> GroupMicrophones()
    {
        var entries = Microphones.Any(m => m.Device.Kind == DeviceKind.All)
            ? Microphones.Where(m => m.Device.Kind == DeviceKind.All)
            : Microphones;
        return [.. entries.GroupBy(m => m.Device).Select(g => (IReadOnlyList<MicrophoneConfig>)[.. g])];
    }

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
        AfkSilenceThreshold = Math.Clamp(AfkSilenceThreshold, 0, 100);
        Overlay.Size = Math.Clamp(Overlay.Size, 16, 512);
        Overlay.ActivityIndicator.Threshold = Math.Clamp(Overlay.ActivityIndicator.Threshold, 0, 100);
        Sound.Volume = Math.Clamp(Sound.Volume, 0, 100);
    }
}