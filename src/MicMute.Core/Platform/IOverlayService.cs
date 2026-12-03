using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform;

public interface IOverlayService : IDisposable
{
    bool IsSupported { get; }

    string? UnsupportedReason { get; }

    void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon);

    void Hide();

    void SetState(MicState state);

    void SetActivity(bool active);

    void ToggleVisible();

    void ToggleLock();

    /// <summary>The user dragged the overlay (positions list updated in the config object).</summary>
    event Action? PositionsChanged;
}

// ------------------------------------------------------------------ Apps / windows / idle
