using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Input;

/// <summary>
/// Reads game controllers and feeds their buttons to the <see cref="HotkeyEngine"/> (events carry
/// <see cref="InputEvent.Device"/>). Works next to any keyboard backend: controllers never need the
/// keyboard's permissions, and their buttons can't be hidden from games.
/// </summary>
public interface IGamepadService : IDisposable
{
    /// <summary>Controllers connected now.</summary>
    IReadOnlyList<GamepadInfo> Connected { get; }

    bool IsRunning { get; }

    /// <summary>Raised on a background thread when a controller connects or disconnects.</summary>
    event Action? DevicesChanged;

    void Start(HotkeyEngine engine);

    void Stop();
}