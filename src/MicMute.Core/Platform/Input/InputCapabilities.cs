using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Input;

[Flags]
public enum InputCapabilities
{
    None = 0,
    ModifierOnly = 1,
    SidedModifiers = 2,
    MouseButtons = 4,
    Suppression = 8,
    KeyRelease = 16,

    /// <summary>The desktop owns the key binding (portal); MicMute can only suggest keys.</summary>
    DesktopBound = 32,

    All = ModifierOnly | SidedModifiers | MouseButtons | Suppression | KeyRelease,
}