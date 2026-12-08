using MicMute.Platform.Linux.Wayland.Native;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>Receives one event of a <see cref="WaylandProxy"/>, with its arguments as libwayland decoded them.</summary>
internal unsafe delegate void WaylandEventHandler(uint opcode, WlArgument* args);