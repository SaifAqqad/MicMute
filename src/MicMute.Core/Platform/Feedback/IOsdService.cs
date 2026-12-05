using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Feedback;

public interface IOsdService : IDisposable
{
    /// <summary>True when the desktop has its own OSD that MicMute can use (KDE Plasma, GNOME extension).</summary>
    bool HasSystemOsd { get; }

    void Show(OsdRequest request);

    /// <summary>Shows a draggable OSD to pick a position; completes with the chosen position or null if cancelled.</summary>
    Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme);
}