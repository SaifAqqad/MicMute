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
        if (GnomeShellExtension.CanManageUpdates)
        {
            var managed = GnomeShellExtension.ManagesUpdates;
            items.Add(new PermissionItem("gnome-extension-updates", Localizer.Current.Get(StringsKeys.permissions_gnome_updates),
                Localizer.Current.Get(managed ? StringsKeys.permissions_gnome_managed : StringsKeys.permissions_gnome_adopt),
                managed ? PermissionStatus.Ok : PermissionStatus.Info,
                managed ? null : Localizer.Current.Get(StringsKeys.permissions_gnome_enableUpdates)));
        }
    }

    /// <summary>
    /// Show the bundled installer only when MicMute can write to the extension folder.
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
        var canInstall = GnomeShellExtension.CanInstall;
        return new PermissionItem("gnome-extension", title, description, PermissionStatus.Recommended,
            canInstall ? Localizer.Current.Get(StringsKeys.common_install) : null,
            Details: Localizer.Current.Get(canInstall ? StringsKeys.permissions_gnome_installInfo : StringsKeys.permissions_gnome_manual));
    }

    [SupportedOSPlatform("linux")]
    private bool IsDirectInput() => host.Services.Input is EvdevInputBackend;

    [SupportedOSPlatform("linux")]
    private static async Task<PermissionActionResult> RunLinuxPermissionActionAsync(string id) => id switch
    {
        "evdev" or "input" => await GrantDirectInputAsync(),
        "gnome-extension" => await InstallGnomeExtensionAsync(),
        "gnome-extension-updates" => EnableGnomeExtensionUpdates(),
        "gnome-extension-enable" => await EnableGnomeExtensionAsync(),
        _ => PermissionActionResult.None,
    };

    [SupportedOSPlatform("linux")]
    private static PermissionActionResult EnableGnomeExtensionUpdates()
    {
        try
        {
            return GnomeShellExtension.EnableUpdates()
                ? PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_gnome_reload))
                : PermissionActionResult.None;
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Taking over GNOME extension updates failed: {ex.Message}");
            return PermissionActionResult.Failed(Localizer.Current.Get(StringsKeys.permissions_gnome_installFailed, MessageArguments.FromValues(ex.Message)));
        }
    }

    [SupportedOSPlatform("linux")]
    private static async Task<PermissionActionResult> InstallGnomeExtensionAsync()
    {
        try
        {
            return await GnomeShellExtension.InstallAsync()
                ? await GnomeExtensionStartedAsync()
                : PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_gnome_logInAgain));
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Installing the GNOME Shell extension failed: {ex.Message}");
            return PermissionActionResult.Failed(Localizer.Current.Get(StringsKeys.permissions_gnome_installFailed, MessageArguments.FromValues(ex.Message)));
        }
    }

    /// <summary>GNOME Shell can only turn on an extension it found at login; otherwise it starts at the next one.</summary>
    [SupportedOSPlatform("linux")]
    private static async Task<PermissionActionResult> EnableGnomeExtensionAsync()
    {
        try
        {
            return await GnomeShellExtension.TurnOnAsync()
                ? await GnomeExtensionStartedAsync()
                : PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_gnome_logInAgain));
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Turning on the GNOME Shell extension failed: {ex.Message}");
            return PermissionActionResult.Failed(Localizer.Current.Get(StringsKeys.permissions_gnome_enableFailed, MessageArguments.FromValues(ex.Message)));
        }
    }

    /// <summary>GNOME said it turned the extension on; wait for it to answer, so the refreshed row shows it running.</summary>
    [SupportedOSPlatform("linux")]
    private static async Task<PermissionActionResult> GnomeExtensionStartedAsync() =>
        await GnomeShellExtension.WaitUntilRunningAsync() is { } problem
            ? PermissionActionResult.Failed(problem)
            : PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_gnome_started));

    [SupportedOSPlatform("linux")]
    private static async Task<PermissionActionResult> GrantDirectInputAsync()
    {
        var error = await DirectInputPermissions.InstallUdevRuleAsync();
        return error is not null
            ? PermissionActionResult.Failed(error)
            : new PermissionActionResult(Localizer.Current.Get(StringsKeys.permissions_evdev_granted), Backend: LinuxHotkeyBackend.Evdev);
    }
}