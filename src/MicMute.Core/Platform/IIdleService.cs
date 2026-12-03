using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform;

public interface IIdleService
{
    /// <summary>Time since the last physical keyboard/mouse input, or null if unknown.</summary>
    TimeSpan? GetIdleTime();
}

// ------------------------------------------------------------------ Misc
