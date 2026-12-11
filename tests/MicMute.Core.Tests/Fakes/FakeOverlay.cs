using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeOverlay : IOverlayService
{
    public List<string> Calls { get; } = [];

    /// <summary>Every countdown value sent, null for "removed".</summary>
    public List<int?> Countdowns { get; } = [];

    public bool IsSupported => true;

    public string? UnsupportedReason => null;

    public string? Limitation => null;

    public bool OverFullscreenIsOptional => false;

    public event Action? PositionsChanged;

    public void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon) => Calls.Add("show");

    public void Hide() => Calls.Add("hide");

    public List<MicState> States { get; } = [];

    public void SetState(MicState state) => States.Add(state);

    public List<bool> Activity { get; } = [];

    public void SetActivity(bool active) => Activity.Add(active);

    public void SetCountdown(int? seconds) => Countdowns.Add(seconds);

    public void ToggleVisible() => Calls.Add("toggle-visible");

    public void ToggleLock() => Calls.Add("toggle-lock");

    public void BringToFront() => Calls.Add("bring-to-front");

    public void Move() => PositionsChanged?.Invoke();

    public void Dispose()
    {
    }
}