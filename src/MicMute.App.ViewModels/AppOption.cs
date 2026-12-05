using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;

namespace MicMute.App.ViewModels;

public sealed record AppOption(string Match, string DisplayName)
{
    public override string ToString() => DisplayName;
}