namespace MicMute.Core.Hotkeys;

/// <summary>
/// Which brand's names and symbols a controller's buttons carry. Only changes how buttons are shown:
/// hotkeys store positions (<see cref="Key.GamepadSouth"/>), so they work on any controller.
/// </summary>
public enum GamepadLayout
{
    Generic,
    Xbox,
    PlayStation,
    Nintendo,
}