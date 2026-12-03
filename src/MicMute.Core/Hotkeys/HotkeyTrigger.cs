using System.Text.Json.Serialization;

namespace MicMute.Core.Hotkeys;

public enum HotkeyTrigger
{
    /// <summary>Fires when the trigger key goes down.</summary>
    Press,

    /// <summary>Fires when the trigger key is released (AHK " UP" suffix, or a neutral modifier-only hotkey).</summary>
    Release,
}
