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
    private void AddMacPermissions(List<PermissionItem> items)
    {
        items.Add(MacPermission("mac-input", StringsKeys.permissions_macInput, StringsKeys.permissions_macInput_desc, MacPermissions.HasInputMonitoring, PermissionStatus.Required));
        items.Add(MacPermission("mac-accessibility", StringsKeys.permissions_macAccessibility, StringsKeys.permissions_macAccessibility_desc, MacPermissions.HasAccessibility, PermissionStatus.Recommended));
        items.Add(new PermissionItem("mac-meter", Localizer.Current.Get(StringsKeys.permissions_macMeter), Localizer.Current.Get(StringsKeys.permissions_macMeter_desc), PermissionStatus.Info));
        items.Add(new PermissionItem("mac-updates", Localizer.Current.Get(StringsKeys.permissions_macUpdates), Localizer.Current.Get(StringsKeys.permissions_macUpdates_desc), PermissionStatus.Info));
    }

    [SupportedOSPlatform("macos")]
    private PermissionItem MacPermission(string id, ResourceKey title, ResourceKey description, bool isGranted, PermissionStatus missing)
    {
        var needsRestart = isGranted && NeedsMacRestart;
        return new PermissionItem(
            id,
            Localizer.Current.Get(title),
            Localizer.Current.Get(needsRestart ? StringsKeys.input_mac_needsRestart : description),
            isGranted && !needsRestart ? PermissionStatus.Ok : missing,
            needsRestart ? Localizer.Current.Get(StringsKeys.permissions_mac_restart) : isGranted ? null : Localizer.Current.Get(StringsKeys.common_allow));
    }

    [SupportedOSPlatform("macos")]
    private string MacInputActionText() =>
        Localizer.Current.Get(NeedsMacRestart ? StringsKeys.permissions_mac_restart : StringsKeys.permissions_openSettings);

    [SupportedOSPlatform("macos")]
    private bool NeedsMacRestart => host.Services.Input is EventTapBackend { NeedsRestart: true };

    /// <summary>
    /// Asks macOS for the permission. Its list in System Settings is only opened when macOS doesn't
    /// prompt: the prompt links there itself, and would end up hidden behind it.
    /// </summary>
    [SupportedOSPlatform("macos")]
    private async Task<PermissionActionResult> RunMacPermissionActionAsync(string id)
    {
        bool prompts;
        string pane;
        switch (id)
        {
            case "input" when NeedsMacRestart:
            case "mac-input" when NeedsMacRestart && MacPermissions.HasInputMonitoring:
            case "mac-accessibility" when NeedsMacRestart && MacPermissions.HasAccessibility:
                host.RestartOnMac();
                return PermissionActionResult.None;
            case "input":
            case "mac-input":
                prompts = await MacPermissions.RequestInputMonitoringAsync();
                pane = "Privacy_ListenEvent";
                break;
            case "mac-accessibility":
                prompts = await MacPermissions.RequestAccessibilityAsync();
                pane = "Privacy_Accessibility";
                break;
            default:
                return PermissionActionResult.None;
        }

        if (!prompts)
        {
            AppHost.OpenPath(PrivacySettings + pane);
        }

        return PermissionActionResult.Done(Localizer.Current.Get(StringsKeys.permissions_mac_turnOn));
    }
}