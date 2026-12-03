using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;

namespace MicMute.App.ViewModels;

public enum PermissionStatus
{
    Ok,
    Recommended,
    Required,
    Info,
}