namespace MicMute.Core.Hotkeys;

/// <summary>A raw key or mouse-button event from a platform input backend.</summary>
/// <param name="Key">The physical key (side-specific for modifiers).</param>
/// <param name="IsDown">True for press, false for release. Wheel events are reported as presses.</param>
/// <param name="IsRepeat">OS auto-repeat of a held key.</param>
/// <param name="IsInjected">Synthesized input (ours or another app's); passed through and not matched.</param>
/// <param name="TimestampMs">Monotonic milliseconds.</param>
/// <param name="Device">
/// Which game controller a gamepad button came from, so a chord counts only when one controller
/// holds all of its buttons. Zero for keyboards and mice.
/// </param>
public readonly record struct InputEvent(Key Key, bool IsDown, bool IsRepeat = false, bool IsInjected = false, long TimestampMs = 0, int Device = 0);