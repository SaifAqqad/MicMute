using System.Text;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Desktop;

public enum LinuxDesktop
{
    Unknown,
    Gnome,
    Kde,
    Cinnamon,
    Xfce,
    Mate,
    Budgie,
    Cosmic,
    Hyprland,
    Sway,
    Other,
}
