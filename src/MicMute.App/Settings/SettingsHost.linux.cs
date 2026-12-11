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
    private static async Task<PermissionActionResult> RunLinuxPermissionActionAsync(string id) => id switch
    {
        "evdev" or "input" => await GrantDirectInputAsync(),
        "gnome-extension" => await InstallGnomeExtensionAsync(),
        "gnome-extension-local" => await InstallGnomeExtensionLocallyAsync(),
        "gnome-extension-enable" => await EnableGnomeExtensionAsync(),
        _ => PermissionActionResult.None,
    };

    /// <summary>Through GNOME's own dialog for extensions.gnome.org; the website when GNOME can't show it.</summary>
    [SupportedOSPlatform("linux")]
    private static async Task<PermissionActionResult> InstallGnomeExtensionAsync()
    {
        try
        {
            if (!await GnomeShellExtension.InstallAsync())
            {
                return PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_gnome_installCanceled));
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"GNOME's extension installer failed: {ex.Message}");
            AppHost.OpenPath("https://extensions.gnome.org/");
            return PermissionActionResult.Failed(Localizer.Current.Get(StringsKeys.permissions_gnome_openedWebsite, MessageArguments.FromValues(ex.Message)));
        }

        return await GnomeExtensionStartedAsync();
    }

    [SupportedOSPlatform("linux")]
    private static async Task<PermissionActionResult> InstallGnomeExtensionLocallyAsync()
    {
        try
        {
            return await GnomeShellExtension.InstallLocallyAsync()
                ? await GnomeExtensionStartedAsync()
                : PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_gnome_logInAgain));
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Direct install of the GNOME Shell extension failed: {ex.Message}");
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