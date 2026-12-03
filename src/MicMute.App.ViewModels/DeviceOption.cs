using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;

namespace MicMute.App.ViewModels;

public sealed record DeviceOption(DeviceSelector Selector, string DisplayName, string? Detail = null)
{
    public override string ToString() => DisplayName;
}