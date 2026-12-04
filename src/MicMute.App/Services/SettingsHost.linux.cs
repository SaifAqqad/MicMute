using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Platform.Linux.Desktop;
using MicMute.Platform.Linux.Input;
using RentADeveloper.ResXLocalization;
using System.Runtime.Versioning;

namespace MicMute.App.Services;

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

        items.Add(GnomeShellExtension.IsAvailable
            ? new PermissionItem("gnome-extension", Localizer.Current.Get(StringsKeys.permissions_gnome), Localizer.Current.Get(StringsKeys.permissions_gnome_ok), PermissionStatus.Ok)
            : new PermissionItem("gnome-extension", Localizer.Current.Get(StringsKeys.permissions_gnome), Localizer.Current.Get(StringsKeys.permissions_gnome_missing), PermissionStatus.Recommended, Localizer.Current.Get(StringsKeys.common_install)));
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

        host.Services.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.permissions_evdev_granted));
        return true;
    }
}