using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Input;

/// <summary>A connected game controller.</summary>
/// <param name="Id">Identifies this connection in <see cref="InputEvent.Device"/>; a reconnect gets a new one.</param>
/// <param name="Name">What the system calls it, tidied up ("DualSense Wireless Controller").</param>
/// <param name="HardwareId">USB vendor and product ID as "054c:0ce6", or null when the system doesn't say.</param>
/// <param name="Layout">Whose button names it carries.</param>
public sealed record GamepadInfo(int Id, string Name, string? HardwareId, GamepadLayout Layout);