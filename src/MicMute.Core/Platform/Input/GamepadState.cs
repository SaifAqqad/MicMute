using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Input;

/// <summary>
/// One connected controller's buttons. Platform readers report what they see (a single button, or
/// a whole report's worth) and this passes only the changes on to the engine, so readers that poll
/// or get full reports don't have to diff.
/// </summary>
public sealed class GamepadState(GamepadInfo info, HotkeyEngine engine)
{
    private readonly HashSet<Key> _held = [];
    private readonly HashSet<Key> _scratch = [];

    public GamepadInfo Info { get; } = info;

    /// <summary>Analog triggers count as pressed past this point (0–1)...</summary>
    public const double TriggerPress = 0.5;

    /// <summary>...and as released below this one, so a trigger resting near the middle doesn't flicker.</summary>
    public const double TriggerRelease = 0.3;

    public void Set(Key key, bool down, long timestampMs = 0)
    {
        if (key == Key.Unknown || (down ? !_held.Add(key) : !_held.Remove(key)))
        {
            return;
        }

        engine.Process(new InputEvent(key, down, TimestampMs: timestampMs, Device: Info.Id));
    }

    /// <summary>An analog trigger at <paramref name="value"/> (0–1), with hysteresis.</summary>
    public void SetAnalog(Key key, double value, long timestampMs = 0)
    {
        if (_held.Contains(key) ? value < TriggerRelease : value >= TriggerPress)
        {
            Set(key, !_held.Contains(key), timestampMs);
        }
    }

    /// <summary>A D-pad reported as a hat switch: 0 is up, counting clockwise in eighths; anything else is centered.</summary>
    public void SetHat(int direction, long timestampMs = 0)
    {
        var (up, right, down, left) = GamepadMaps.HatToDpad(direction);
        Set(Key.GamepadDpadUp, up, timestampMs);
        Set(Key.GamepadDpadRight, right, timestampMs);
        Set(Key.GamepadDpadDown, down, timestampMs);
        Set(Key.GamepadDpadLeft, left, timestampMs);
    }

    /// <summary>
    /// Every button in <paramref name="pressed"/> is down and every other one in <paramref name="scope"/>
    /// is up: for readers that get the full state at once (XInput, HID reports).
    /// </summary>
    public void SetAll(IEnumerable<Key> pressed, IEnumerable<Key> scope, long timestampMs = 0)
    {
        _scratch.Clear();
        _scratch.UnionWith(pressed);
        foreach (var key in scope)
        {
            if (!_scratch.Contains(key))
            {
                Set(key, false, timestampMs);
            }
        }

        foreach (var key in _scratch)
        {
            Set(key, true, timestampMs);
        }
    }

    /// <summary>The controller is gone: nothing it held counts any more.</summary>
    public void Disconnect()
    {
        _held.Clear();
        engine.ReleaseDevice(Info.Id);
    }
}