using MicMute.App.Hosting;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Input;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Settings;

/// <summary>The Permissions &amp; integrations page: shared rows, then the current OS's rows.</summary>
internal sealed partial class SettingsHost
{
    public IReadOnlyList<PermissionItem> GetPermissions()
    {
        var items = new List<PermissionItem> { InputPermission() };

        if (OperatingSystem.IsLinux())
        {
            AddLinuxPermissions(items);
        }
        else if (OperatingSystem.IsMacOS())
        {
            AddMacPermissions(items);
        }
        else if (OperatingSystem.IsWindows())
        {
            AddWindowsPermissions(items);
        }

        items.Add(OverlayPermission());
        items.Add(OpenRgbPermission());
        return items;
    }

    public async Task<PermissionActionResult> RunPermissionActionAsync(string id)
    {
        if (id == "openrgb")
        {
            AppHost.OpenPath("https://openrgb.org/");
        }
        else if (OperatingSystem.IsLinux())
        {
            return await RunLinuxPermissionActionAsync(id);
        }
        else if (OperatingSystem.IsMacOS())
        {
            return RunMacPermissionAction(id);
        }

        return PermissionActionResult.None;
    }

    private PermissionItem InputPermission()
    {
        var input = host.Services.Input;
        var title = Localizer.Current.Get(StringsKeys.permissions_hotkeys, MessageArguments.FromValues(input.Name));
        return input.Status switch
        {
            InputBackendStatus.Running => new PermissionItem("input", title, input.StatusMessage ?? Localizer.Current.Get(StringsKeys.permissions_hotkeys_running), PermissionStatus.Ok),
            InputBackendStatus.NeedsPermission => new PermissionItem("input", title, input.StatusMessage ?? Localizer.Current.Get(StringsKeys.permissions_hotkeys_needsPermission), PermissionStatus.Required, InputActionText()),
            _ => new PermissionItem("input", title, input.StatusMessage ?? Localizer.Current.Get(StringsKeys.permissions_hotkeys_notRunning), PermissionStatus.Required),
        };
    }

    private string? InputActionText()
    {
        if (OperatingSystem.IsLinux() && IsDirectInput())
        {
            return Localizer.Current.Get(StringsKeys.permissions_grantAccess);
        }

        return IsMacOS ? Localizer.Current.Get(StringsKeys.permissions_openSettings) : null;
    }

    private PermissionItem OverlayPermission()
    {
        var overlay = host.Services.Overlay;
        return overlay is { IsSupported: true }
            ? overlay.Limitation is { } limitation
                ? new PermissionItem("overlay", Localizer.Current.Get(StringsKeys.permissions_overlay), limitation, PermissionStatus.Info)
                : new PermissionItem("overlay", Localizer.Current.Get(StringsKeys.permissions_overlay), Localizer.Current.Get(StringsKeys.permissions_overlay_ok), PermissionStatus.Ok)
            : new PermissionItem("overlay", Localizer.Current.Get(StringsKeys.permissions_overlay), overlay?.UnsupportedReason ?? Localizer.Current.Get(StringsKeys.permissions_overlay_unavailable), PermissionStatus.Info);
    }

    private PermissionItem OpenRgbPermission()
    {
        var openRgb = host.Services.Lighting.FirstOrDefault(l => l.Kind == "OpenRGB");
        return openRgb is { IsAvailable: true }
            ? new PermissionItem("openrgb", "OpenRGB", Localizer.Current.Get(StringsKeys.permissions_openRgb_ok), PermissionStatus.Ok)
            : new PermissionItem("openrgb", "OpenRGB", Localizer.Current.Get(StringsKeys.permissions_openRgb_missing), PermissionStatus.Info, Localizer.Current.Get(StringsKeys.permissions_openRgb_get));
    }
}