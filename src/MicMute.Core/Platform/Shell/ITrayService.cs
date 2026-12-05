using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Shell;

public interface ITrayService : IDisposable
{
    bool IsAvailable { get; }

    void Update(TrayState state);

    /// <summary>Menu item activated. <c>alternate</c> = Shift (Windows) / Option (macOS) held or alternate item chosen.</summary>
    event Action<string, bool>? ItemInvoked;

    /// <summary>Primary click on the icon (toggle when <see cref="TrayState.ClickToggles"/>).</summary>
    event Action? Activated;
}

// ------------------------------------------------------------------ OSD / overlay