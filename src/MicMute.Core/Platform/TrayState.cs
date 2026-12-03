using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform;

public sealed record TrayState(MicState? State, string Tooltip, IReadOnlyList<TrayMenuItem> Menu, bool ClickToggles);
