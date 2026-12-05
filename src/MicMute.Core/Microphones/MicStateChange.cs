using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Runtime;

namespace MicMute.Core.Microphones;

/// <param name="HotkeyTriggered">Changed by a hotkey/command (true) or externally by the OS/another app (false).</param>
/// <param name="ShowFeedback">Play sound/OSD (only the first controller sharing a hotkey does, as in v1).</param>
public readonly record struct MicStateChange(MicState State, bool HotkeyTriggered, bool ShowFeedback);