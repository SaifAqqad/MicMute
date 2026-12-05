using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Platform.Feedback;

public sealed record OsdRequest(string Text, OsdAccent Accent, MicState? State, OsdConfig Options, bool DarkTheme);