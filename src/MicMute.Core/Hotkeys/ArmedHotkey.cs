namespace MicMute.Core.Hotkeys;

/// <summary>A hotkey waiting for its key to be released (fires on release, optionally only when pressed alone).</summary>
internal sealed class ArmedHotkey(HotkeyGroup group, Key key, bool requireAlone)
{
    public HotkeyGroup Group { get; } = group;

    public Key Key { get; } = key;

    public bool RequireAlone { get; } = requireAlone;

    public bool Interrupted { get; set; }
}
