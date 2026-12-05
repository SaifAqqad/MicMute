using MicMute.App.ViewModels;
using MicMute.Core.Localization;
using MicMute.Platform.MacOS.Input;
using RentADeveloper.ResXLocalization;
using System.Runtime.Versioning;

namespace MicMute.App.Settings;

/// <summary>macOS rows of the Permissions page: Input Monitoring and Accessibility.</summary>
internal sealed partial class SettingsHost
{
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

    [SupportedOSPlatform("macos")]
    private static void RunMacPermissionAction(string id)
    {
        switch (id)
        {
            case "mac-input":
            case "input":
                EventTapBackend.RequestAccess(blocking: false);
                break;
            case "mac-accessibility":
                EventTapBackend.RequestAccess(blocking: true);
                break;
        }
    }
}