using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Audio;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Desktop;
using MicMute.Platform.Linux.Input;

namespace MicMute.Platform.Linux;

public sealed class LinuxPlatformOptions
{
    /// <summary>Runs a command on the core thread (DBus control service).</summary>
    public required Func<CommandRequest, CommandResponse> Execute { get; init; }

    /// <summary>Current status snapshot (DBus properties).</summary>
    public required Func<StatusSnapshot> Status { get; init; }

    /// <summary>App-drawn OSD window (X11 / custom position); null to use notifications.</summary>
    public IOsdService? CustomOsd { get; init; }

    /// <summary>App-drawn overlay window for X11 sessions.</summary>
    public IOverlayService? X11Overlay { get; init; }
}
