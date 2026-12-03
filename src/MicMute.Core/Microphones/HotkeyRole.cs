using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using MicMute.Core.Runtime;

namespace MicMute.Core.Microphones;

/// <summary>Which configured hotkey fired.</summary>
public enum HotkeyRole
{
    /// <summary>The mute hotkey, or the single toggle/push-to-talk hotkey.</summary>
    Mute,

    /// <summary>The unmute hotkey (Separate mode).</summary>
    Unmute,
}
