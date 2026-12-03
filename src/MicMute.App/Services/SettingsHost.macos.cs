using MicMute.App.ViewModels;
using MicMute.Platform.MacOS.Input;
using System.Runtime.Versioning;

namespace MicMute.App.Services;

/// <summary>macOS rows of the Permissions page: Input Monitoring and Accessibility.</summary>
internal sealed partial class SettingsHost
{
    [SupportedOSPlatform("macos")]
    private static void AddMacPermissions(List<PermissionItem> items)
    {
        var listen = EventTapBackend.HasListenAccess();
        var accessibility = EventTapBackend.HasAccessibility();
        items.Add(new PermissionItem("mac-input", "Input Monitoring", "Needed to see hotkeys.", listen ? PermissionStatus.Ok : PermissionStatus.Required, listen ? null : "Allow"));
        items.Add(new PermissionItem("mac-accessibility", "Accessibility", "Needed for hotkeys that block the key from other apps.", accessibility ? PermissionStatus.Ok : PermissionStatus.Recommended, accessibility ? null : "Allow"));
        items.Add(new PermissionItem("mac-meter", "Voice activity indicator", "Not available on macOS yet (it needs microphone access and shows the orange indicator).", PermissionStatus.Info));
        items.Add(new PermissionItem("mac-updates", "After updating MicMute", "MicMute isn't notarized, so macOS asks for these permissions again after each update.", PermissionStatus.Info));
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