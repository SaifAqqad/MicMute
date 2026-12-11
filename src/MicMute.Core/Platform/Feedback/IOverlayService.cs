using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Platform.Feedback;

public interface IOverlayService : IDisposable
{
    bool IsSupported { get; }

    string? UnsupportedReason { get; }

    /// <summary>
    /// How the overlay falls short on this desktop although it works (an X11 window on Wayland, no
    /// compositor to make it see-through), for the settings to say so; null when it works fully.
    /// </summary>
    string? Limitation { get; }

    /// <summary>
    /// Staying above fullscreen games slows them down here, so <see cref="OverlayConfig.OverFullscreen"/>
    /// applies. False where the overlay sits on top of them at no cost.
    /// </summary>
    bool OverFullscreenIsOptional { get; }

    void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon);

    void Hide();

    void SetState(MicState state);

    void SetActivity(bool active);

    /// <summary>
    /// Seconds left before the idle mute, shown as a small badge on the overlay; null removes it.
    /// While it counts, the overlay shows even if it's set to show only while muted.
    /// </summary>
    void SetCountdown(int? seconds);

    void ToggleVisible();

    void ToggleLock();

    /// <summary>
    /// Another app came to the front: put the overlay back above it, in case that app keeps itself
    /// on top too (as some borderless fullscreen games do).
    /// </summary>
    void BringToFront();

    /// <summary>The user dragged the overlay (positions list updated in the config object).</summary>
    event Action? PositionsChanged;
}

// ------------------------------------------------------------------ Apps / windows / idle