using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class MicrophoneConfig
{
    public DeviceSelector Device { get; set; } = new();

    public HotkeyMode Mode { get; set; } = HotkeyMode.Toggle;

    /// <summary>For push-to-talk/mute: a short press (&lt; 200 ms) toggles instead.</summary>
    public bool Hybrid { get; set; }

    /// <summary>Mute hotkey; also the toggle/push-to-talk hotkey for single-hotkey modes.</summary>
    public HotkeyDefinition? MuteHotkey { get; set; }

    /// <summary>Unmute hotkey (Separate mode only).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HotkeyDefinition? UnmuteHotkey { get; set; }

    [JsonIgnore]
    public bool IsPushMode => Mode is HotkeyMode.PushToTalk or HotkeyMode.PushToMute;

    [JsonIgnore]
    public bool HasHotkeys => MuteHotkey is { IsEmpty: false } || UnmuteHotkey is { IsEmpty: false };
}
