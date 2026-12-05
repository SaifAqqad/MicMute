using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Audio;

public enum MicState
{
    Unavailable = -1,
    Online = 0,
    Muted = 1,
}

// ------------------------------------------------------------------ Input