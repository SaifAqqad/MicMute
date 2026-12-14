namespace MicMute.Core.Hotkeys;

/// <param name="Gamepad">The kind of controller pressed while recording, for showing its buttons.</param>
public sealed record RecorderOptions(bool Passthrough = false, bool Wildcard = false, GamepadLayout Gamepad = GamepadLayout.Generic);