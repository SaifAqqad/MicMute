using MicMute.Core.Platform.Input;

namespace MicMute.Core.Config;

/// <summary>
/// Matches a game controller by its USB vendor and product ID ("054c:0ce6"), so any controller of
/// that model matches; by name when the system gives no ID.
/// </summary>
public sealed class GamepadMatcher
{
    /// <summary>Shown in the settings, and matched when <see cref="Id"/> is empty.</summary>
    public string Name { get; set; } = string.Empty;

    public string? Id { get; set; }

    public GamepadMatcher()
    {
    }

    public GamepadMatcher(GamepadInfo gamepad)
    {
        Name = gamepad.Name;
        Id = gamepad.HardwareId;
    }

    public bool IsMatch(GamepadInfo gamepad) =>
        !string.IsNullOrWhiteSpace(Id)
            ? string.Equals(Id.Trim(), gamepad.HardwareId, StringComparison.OrdinalIgnoreCase)
            : !string.IsNullOrWhiteSpace(Name) && string.Equals(Name.Trim(), gamepad.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Both describe the same model of controller.</summary>
    public bool SameAs(GamepadMatcher other) =>
        !string.IsNullOrWhiteSpace(Id) || !string.IsNullOrWhiteSpace(other.Id)
            ? string.Equals(Id?.Trim(), other.Id?.Trim(), StringComparison.OrdinalIgnoreCase)
            : string.Equals(Name.Trim(), other.Name.Trim(), StringComparison.OrdinalIgnoreCase);

    public override string ToString() => string.IsNullOrWhiteSpace(Id) ? Name : $"{Name} ({Id})";
}