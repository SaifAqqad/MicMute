using MicMute.Core.Platform;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Platform.MacOS.Audio;
using MicMute.Platform.MacOS.Input;
using MicMute.Platform.MacOS.Shell;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS;

[SupportedOSPlatform("macos")]
public static class MacPlatform
{
    public static PlatformServices Create(IOsdService? osd, IOverlayService? overlay, SoftMuteVolumes softMutes)
    {
        var audio = new MacCoreAudioBackend(softMutes);
        var input = new EventTapBackend();
        var notifications = new MacNotifications();
        return new PlatformServices
        {
            Name = "macOS",
            Audio = audio,
            Input = input,
            Gamepads = new MacGamepadService(),
            Tray = new StatusBarTray(),
            Osd = osd,
            Overlay = overlay,
            Windows = new MacWindowTracker(),
            Idle = input,
            Sound = new MacSoundPlayer(name => string.IsNullOrWhiteSpace(name)
                ? null
                : audio.GetPlaybackDevices().FirstOrDefault(d => d.Name.Contains(name, StringComparison.OrdinalIgnoreCase))?.Id),
            Notifications = notifications,
            Autostart = new MacAutostart(),
            Theme = new MacTheme(),
        };
    }
}