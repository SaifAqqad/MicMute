namespace MicMute.Core.Hotkeys;

/// <summary>What the backend must do with the event.</summary>
/// <param name="Suppress">Block the event from reaching other apps.</param>
/// <param name="SendMenuMask">
/// Before letting this Alt/Win release through, inject a harmless key (Windows: vkE8) so the Start
/// menu / menu bar doesn't open because of a suppressed hotkey (AutoHotkey's "menu mask key").
/// </param>
public readonly record struct InputResult(bool Suppress, bool SendMenuMask = false)
{
    public static InputResult Pass => default;
}
