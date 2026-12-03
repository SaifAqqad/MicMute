using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.DBus;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Desktop;

/// <summary>Session facts: desktop environment and display server.</summary>
public static class LinuxSession
{
    public static LinuxDesktop Desktop { get; } = Detect();

    public static bool IsWayland =>
        string.Equals(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), "wayland", StringComparison.OrdinalIgnoreCase)
        || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    public static bool IsX11 => !IsWayland && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"));

    public static bool IsFlatpak => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FLATPAK_ID"));

    private static LinuxDesktop Detect()
    {
        var current = (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? string.Empty).ToUpperInvariant();
        if (current.Contains("GNOME", StringComparison.Ordinal) || current.Contains("UBUNTU", StringComparison.Ordinal))
        {
            return LinuxDesktop.Gnome;
        }

        if (current.Contains("KDE", StringComparison.Ordinal))
        {
            return LinuxDesktop.Kde;
        }

        if (current.Contains("CINNAMON", StringComparison.Ordinal) || current.Contains("X-CINNAMON", StringComparison.Ordinal))
        {
            return LinuxDesktop.Cinnamon;
        }

        if (current.Contains("XFCE", StringComparison.Ordinal))
        {
            return LinuxDesktop.Xfce;
        }

        if (current.Contains("MATE", StringComparison.Ordinal))
        {
            return LinuxDesktop.Mate;
        }

        if (current.Contains("BUDGIE", StringComparison.Ordinal))
        {
            return LinuxDesktop.Budgie;
        }

        if (current.Contains("COSMIC", StringComparison.Ordinal))
        {
            return LinuxDesktop.Cosmic;
        }

        if (current.Contains("HYPRLAND", StringComparison.Ordinal))
        {
            return LinuxDesktop.Hyprland;
        }

        if (current.Contains("SWAY", StringComparison.Ordinal))
        {
            return LinuxDesktop.Sway;
        }

        return current.Length == 0 ? LinuxDesktop.Unknown : LinuxDesktop.Other;
    }
}