using MicMute.App.Hosting;
using MicMute.App.ViewModels;
using MicMute.Core.Localization;
using MicMute.Platform.MacOS.Input;
using RentADeveloper.ResXLocalization;
using System.Runtime.Versioning;

namespace MicMute.App.Settings;

/// <summary>macOS rows of the Permissions page: Input Monitoring and Accessibility.</summary>
internal sealed partial class SettingsHost
{
    private const string PrivacySettings = "x-apple.systempreferences:com.apple.preference.security?";

    [SupportedOSPlatform("macos")]
    private static void AddMacPermissions(List<PermissionItem> items)
    {
        var listen = EventTapBackend.HasListenAccess();
        var accessibility = EventTapBackend.HasAccessibility();
        items.Add(new PermissionItem("mac-input", Localizer.Current.Get(StringsKeys.permissions_macInput), Localizer.Current.Get(StringsKeys.permissions_macInput_desc), listen ? PermissionStatus.Ok : PermissionStatus.Required, listen ? null : Localizer.Current.Get(StringsKeys.common_allow)));
        items.Add(new PermissionItem("mac-accessibility", Localizer.Current.Get(StringsKeys.permissions_macAccessibility), Localizer.Current.Get(StringsKeys.permissions_macAccessibility_desc), accessibility ? PermissionStatus.Ok : PermissionStatus.Recommended, accessibility ? null : Localizer.Current.Get(StringsKeys.common_allow)));
        items.Add(new PermissionItem("mac-meter", Localizer.Current.Get(StringsKeys.permissions_macMeter), Localizer.Current.Get(StringsKeys.permissions_macMeter_desc), PermissionStatus.Info));
        items.Add(new PermissionItem("mac-updates", Localizer.Current.Get(StringsKeys.permissions_macUpdates), Localizer.Current.Get(StringsKeys.permissions_macUpdates_desc), PermissionStatus.Info));
    }

    /// <summary>
    /// Asks macOS for the permission, then opens its list in System Settings: macOS shows its own
    /// prompt only once, so the button would otherwise do nothing from the second time on.
    /// </summary>
    [SupportedOSPlatform("macos")]
    private static PermissionActionResult RunMacPermissionAction(string id)
    {
        switch (id)
        {
            case "mac-input":
            case "input":
                EventTapBackend.RequestListenAccess();
                AppHost.OpenPath(PrivacySettings + "Privacy_ListenEvent");
                break;
            case "mac-accessibility":
                EventTapBackend.RequestAccessibility();
                AppHost.OpenPath(PrivacySettings + "Privacy_Accessibility");
                break;
            default:
                return PermissionActionResult.None;
        }

        return PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_mac_turnOn));
    }
}