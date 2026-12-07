using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public sealed class MicrophoneConfig
{
    public DeviceSelector Device { get; set; } = new();

    public HotkeyMode Mode { get; set; } = HotkeyMode.Auto;

    /// <summary>Auto mode: what holding the hotkey does. A short press (&lt; 200 ms) always toggles.</summary>
    public HoldAction HoldAction { get; set; } = HoldAction.Unmute;

    /// <summary>
    /// Push-to-talk/mute and Auto: how long the held state lasts after the hotkey is released, so the
    /// last word isn't cut off.
    /// </summary>
    public int ReleaseDelayMs { get; set; } = 100;

    /// <summary>
    /// Read only to upgrade earlier 2.0 configs, which stored Auto as push-to-talk/mute plus this flag.
    /// <see cref="Normalize"/> converts it and clears it, so it's never written back.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hybrid { get; set; }

    /// <summary>Mute hotkey; also the toggle/push-to-talk hotkey for single-hotkey modes.</summary>
    public HotkeyDefinition? MuteHotkey { get; set; }

    /// <summary>Unmute hotkey (Separate mode only).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HotkeyDefinition? UnmuteHotkey { get; set; }

    /// <summary>Push-to-talk, push-to-mute or Auto: the hotkey also acts when it's released.</summary>
    [JsonIgnore]
    public bool IsPushMode => Mode is HotkeyMode.PushToTalk or HotkeyMode.PushToMute or HotkeyMode.Auto;

    /// <summary>Holding the hotkey mutes (push-to-mute, or Auto set to mute), so the resting state is live.</summary>
    [JsonIgnore]
    public bool MutesWhileHeld => Mode == HotkeyMode.PushToMute || (Mode == HotkeyMode.Auto && HoldAction == HoldAction.Mute);

    [JsonIgnore]
    public bool HasHotkeys => MuteHotkey is { IsEmpty: false } || UnmuteHotkey is { IsEmpty: false };

    /// <summary>Turns the older "push-to-talk/mute + Hybrid" shape into Auto with the matching hold action and clamps values.</summary>
    public void Normalize()
    {
        if (Hybrid && Mode is HotkeyMode.PushToTalk or HotkeyMode.PushToMute)
        {
            HoldAction = Mode == HotkeyMode.PushToMute ? HoldAction.Mute : HoldAction.Unmute;
            Mode = HotkeyMode.Auto;
        }

        Hybrid = false;
        ReleaseDelayMs = Math.Clamp(ReleaseDelayMs, 0, 5000);
    }
}