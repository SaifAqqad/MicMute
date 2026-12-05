using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Platform.Shell;

public sealed record TrayState(MicState? State, string Tooltip, IReadOnlyList<TrayMenuItem> Menu, bool ClickToggles);