using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Input;

public enum InputBackendStatus
{
    Stopped,
    Running,

    /// <summary>Needs a permission the user hasn't granted (macOS Accessibility, Linux /dev/input).</summary>
    NeedsPermission,

    Failed,
}