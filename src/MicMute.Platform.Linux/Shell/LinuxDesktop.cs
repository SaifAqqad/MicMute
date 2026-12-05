using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Platform.Linux.DBus;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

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