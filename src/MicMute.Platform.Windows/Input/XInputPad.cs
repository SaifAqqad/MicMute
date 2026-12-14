using MicMute.Core.Platform.Input;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Input;

/// <summary>A controller in one of XInput's four slots.</summary>
[SupportedOSPlatform("windows")]
internal sealed class XInputPad(GamepadState state)
{
    public GamepadState State { get; } = state;

    /// <summary>XInput counts state changes: an unchanged packet number means nothing to do.</summary>
    public uint? Packet { get; set; }
}