using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public sealed class HotkeySettings
{
    public LinuxHotkeyBackend LinuxBackend { get; set; } = LinuxHotkeyBackend.Auto;

    /// <summary>Read game controllers, for controller hotkeys and controller-linked profiles.</summary>
    public bool Gamepads { get; set; } = true;

    /// <summary>Overlay show/hide hotkey (v1: Ctrl+Alt+F9).</summary>
    public HotkeyDefinition? OverlayToggle { get; set; } = new() { Keys = [Key.Control, Key.Alt, Key.F9] };

    /// <summary>Overlay lock/unlock hotkey (v1: Ctrl+Alt+F10).</summary>
    public HotkeyDefinition? OverlayLock { get; set; } = new() { Keys = [Key.Control, Key.Alt, Key.F10] };
}