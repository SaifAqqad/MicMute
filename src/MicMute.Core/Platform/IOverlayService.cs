using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform;

public interface IOverlayService : IDisposable
{
    bool IsSupported { get; }

    string? UnsupportedReason { get; }

    /// <summary>
    /// Staying above fullscreen games slows them down here, so <see cref="OverlayConfig.OverFullscreen"/>
    /// applies. False where the overlay sits on top of them at no cost.
    /// </summary>
    bool OverFullscreenIsOptional { get; }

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