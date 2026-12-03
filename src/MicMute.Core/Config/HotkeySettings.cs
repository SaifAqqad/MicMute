using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class HotkeySettings
{
    public LinuxHotkeyBackend LinuxBackend { get; set; } = LinuxHotkeyBackend.Auto;

    /// <summary>Overlay show/hide hotkey (v1: Ctrl+Alt+F9).</summary>
    public HotkeyDefinition? OverlayToggle { get; set; } = new() { Keys = [Key.Control, Key.Alt, Key.F9] };

    /// <summary>Overlay lock/unlock hotkey (v1: Ctrl+Alt+F10).</summary>
    public HotkeyDefinition? OverlayLock { get; set; } = new() { Keys = [Key.Control, Key.Alt, Key.F10] };
}
