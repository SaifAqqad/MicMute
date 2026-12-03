using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public enum HotkeyMode
{
    /// <summary>Separate mute and unmute hotkeys (v1 type 0).</summary>
    Separate,

    /// <summary>One hotkey toggles (v1 type 1).</summary>
    Toggle,

    /// <summary>Unmuted while held (v1 type 2).</summary>
    PushToTalk,

    /// <summary>Muted while held (v1 type 3, "Inverted").</summary>
    PushToMute,
}
