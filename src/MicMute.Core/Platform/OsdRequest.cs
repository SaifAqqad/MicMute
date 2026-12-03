using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform;

public sealed record OsdRequest(string Text, OsdAccent Accent, MicState? State, OsdConfig Options, bool DarkTheme);
