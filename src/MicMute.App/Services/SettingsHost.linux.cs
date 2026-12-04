using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Platform.Linux.Desktop;
using MicMute.Platform.Linux.Input;
using System.Runtime.Versioning;

namespace MicMute.App.Services;

/// <summary>Linux rows of the Permissions page: Direct input access, tray host and the GNOME extension.</summary>
internal sealed partial class SettingsHost
{
    [SupportedOSPlatform("linux")]
    private void AddLinuxPermissions(List<PermissionItem> items)
    {
        items.Add(EvdevInputBackend.HasAccess()
            ? new PermissionItem("evdev", "Direct input access", "MicMute can read keyboards and mice, so every hotkey works on Wayland (Settings ▸ App settings ▸ How hotkeys are read).", PermissionStatus.Ok)
            : new PermissionItem("evdev", "Direct input access",
                "Lets every hotkey work on Wayland, including single modifiers and mouse buttons. Installs a udev rule (asks for your password); any app you run could then read keystrokes, as on X11.",
                PermissionStatus.Recommended, "Grant access"));

        items.Add(host.Services.Tray is { IsAvailable: true }
            ? new PermissionItem("tray", "Tray icon", "Your panel shows MicMute's tray icon.", PermissionStatus.Ok)
            : new PermissionItem("tray", "Tray icon", "No tray host found. On GNOME, install the AppIndicator extension or the MicMute extension.", PermissionStatus.Info));

        if (LinuxSession.Desktop != LinuxDesktop.Gnome)
        {
            return;
        }

        items.Add(GnomeShellExtension.IsAvailable
            ? new PermissionItem("gnome-extension", "MicMute GNOME extension", "Native OSD, overlay and app detection are active.", PermissionStatus.Ok)
            : new PermissionItem("gnome-extension", "MicMute GNOME extension",
                "Adds GNOME's own OSD, an overlay above fullscreen apps and linked-app detection on Wayland.", PermissionStatus.Recommended, "Install"));
    }

    [SupportedOSPlatform("linux")]
    private async Task<LinuxHotkeyBackend?> RunLinuxPermissionActionAsync(string id)
    {
        switch (id)
        {
            case "evdev":
            case "input":
                return await GrantDirectInputAsync() ? LinuxHotkeyBackend.Evdev : null;
            case "gnome-extension":
                try
                {
                    await GnomeShellExtension.InstallAsync();
                }
                catch
                {
                    AppHost.OpenPath("https://extensions.gnome.org/");
                }

                break;
        }

        return null;
    }

    [SupportedOSPlatform("linux")]
    /// <returns>True when access was granted; the caller switches hotkeys to Direct input.</returns>
    private async Task<bool> GrantDirectInputAsync()
    {
        var error = await DirectInputPermissions.InstallUdevRuleAsync();
        if (error is not null)
        {
            host.Services.Notifications?.Notify("MicMute", error);
            return false;
        }

        host.Services.Notifications?.Notify("MicMute", "Direct input access granted. Switching hotkeys to Direct input.");
        return true;
    }
}