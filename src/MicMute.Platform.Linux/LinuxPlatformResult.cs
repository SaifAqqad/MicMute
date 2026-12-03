using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Audio;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Desktop;
using MicMute.Platform.Linux.Input;

namespace MicMute.Platform.Linux;

public sealed class LinuxPlatformResult
{
    public required PlatformServices Services { get; init; }

    public required MicMuteDBusService DBus { get; init; }

    public required PulseAudioBackend Audio { get; init; }
}
