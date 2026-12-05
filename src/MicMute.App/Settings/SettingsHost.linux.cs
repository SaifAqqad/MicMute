using MicMute.App.Hosting;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Platform.Linux.Gnome;
using MicMute.Platform.Linux.Input;
using MicMute.Platform.Linux.Shell;
using RentADeveloper.ResXLocalization;
using System.Runtime.Versioning;

namespace MicMute.App.Settings;

/// <summary>Linux rows of the Permissions page: Direct input access, tray host and the GNOME extension.</summary>
internal sealed partial class SettingsHost
{
    [SupportedOSPlatform("linux")]
    private void AddLinuxPermissions(List<PermissionItem> items)
    {
        items.Add(EvdevInputBackend.HasAccess()
            ? new PermissionItem("evdev", Localizer.Current.Get(StringsKeys.permissions_evdev), Localizer.Current.Get(StringsKeys.permissions_evdev_ok), PermissionStatus.Ok)
            : new PermissionItem("evdev", Localizer.Current.Get(StringsKeys.permissions_evdev), Localizer.Current.Get(StringsKeys.permissions_evdev_missing), PermissionStatus.Recommended, Localizer.Current.Get(StringsKeys.permissions_grantAccess)));

        items.Add(host.Services.Tray is { IsAvailable: true }
            ? new PermissionItem("tray", Localizer.Current.Get(StringsKeys.permissions_tray), Localizer.Current.Get(StringsKeys.permissions_tray_ok), PermissionStatus.Ok)
            : new PermissionItem("tray", Localizer.Current.Get(StringsKeys.permissions_tray), Localizer.Current.Get(StringsKeys.permissions_tray_missing), PermissionStatus.Info));

        if (LinuxSession.Desktop != LinuxDesktop.Gnome)
        {
            return;
        }

        items.Add(GnomeExtensionPermission());
    }

    /// <summary>
    /// Running, waiting for the next login, installed but off, or missing. When missing, the user picks
    /// between extensions.gnome.org (starts at once, updates itself) and the copy bundled with the app
    /// (starts at the next login); the description spells out that trade-off.
    /// </summary>
    [SupportedOSPlatform("linux")]
    private static PermissionItem GnomeExtensionPermission()
    {
        var title = Localizer.Current.Get(StringsKeys.permissions_gnome);
        if (GnomeShellExtension.IsAvailable)
        {
            return new PermissionItem("gnome-extension", title, Localizer.Current.Get(StringsKeys.permissions_gnome_ok), PermissionStatus.Ok);
        }

        if (GnomeShellExtension.IsPendingLogin)
        {
            return new PermissionItem("gnome-extension", title, Localizer.Current.Get(StringsKeys.permissions_gnome_pendingLogin), PermissionStatus.Info);
        }

        if (GnomeShellExtension.IsInstalled)
        {
            return new PermissionItem("gnome-extension-enable", title, Localizer.Current.Get(StringsKeys.permissions_gnome_installed), PermissionStatus.Recommended,
                Localizer.Current.Get(StringsKeys.permissions_gnome_turnOn));
        }

        var description = Localizer.Current.Get(StringsKeys.permissions_gnome_missing);
        return GnomeShellExtension.CanInstallLocally
            ? new PermissionItem("gnome-extension", title, description, PermissionStatus.Recommended,
                Localizer.Current.Get(StringsKeys.common_install), "gnome-extension-local", Localizer.Current.Get(StringsKeys.permissions_gnome_installDirect),
                Localizer.Current.Get(StringsKeys.permissions_gnome_choice))
            : new PermissionItem("gnome-extension", title, description, PermissionStatus.Recommended, Localizer.Current.Get(StringsKeys.common_install));
    }

    [SupportedOSPlatform("linux")]
    private bool IsDirectInput() => host.Services.Input is EvdevInputBackend;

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
            case "gnome-extension-local":
                await InstallGnomeExtensionLocallyAsync();
                break;
            case "gnome-extension-enable":
                await EnableGnomeExtensionAsync();
                break;
        }

        return null;
    }

    [SupportedOSPlatform("linux")]
    private async Task InstallGnomeExtensionLocallyAsync()
    {
        try
        {
            if (await GnomeShellExtension.InstallLocallyAsync())
            {
                await WaitForGnomeExtensionAsync();
                return;
            }

            host.Services.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.permissions_gnome_pendingLogin));
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Direct install of the GNOME Shell extension failed: {ex.Message}");
            host.Services.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.permissions_gnome_installFailed, MessageArguments.FromValues(ex.Message)));
        }
    }

    /// <summary>GNOME Shell can only turn on an extension it found at login; otherwise the user has to log in again.</summary>
    [SupportedOSPlatform("linux")]
    private async Task EnableGnomeExtensionAsync()
    {
        bool enabled;
        try
        {
            enabled = await GnomeShellExtension.EnableAsync();
        }
        catch (Exception ex)
        {
            Log.Debug("Gnome", $"EnableExtension failed: {ex.Message}");
            enabled = false;
        }

        if (enabled)
        {
            await WaitForGnomeExtensionAsync();
        }
        else
        {
            host.Services.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.permissions_gnome_pendingLogin));
        }
    }

    /// <summary>The extension claims its bus name a moment after GNOME enables it; wait so the refreshed row shows it running.</summary>
    [SupportedOSPlatform("linux")]
    private static async Task WaitForGnomeExtensionAsync()
    {
        for (var i = 0; i < 20 && !GnomeShellExtension.IsAvailable; i++)
        {
            await Task.Delay(100);
        }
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

        host.Services.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.permissions_evdev_granted));
        return true;
    }
}