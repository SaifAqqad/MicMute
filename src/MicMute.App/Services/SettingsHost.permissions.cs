using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Platform;

namespace MicMute.App.Services;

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

    public async Task<LinuxHotkeyBackend?> RunPermissionActionAsync(string id)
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
            RunMacPermissionAction(id);
        }

        return null;
    }

    private PermissionItem InputPermission()
    {
        var input = host.Services.Input;
        var title = $"Hotkeys: {input.Name}";
        return input.Status switch
        {
            InputBackendStatus.Running => new PermissionItem("input", title, input.StatusMessage ?? "Listening for hotkeys.", PermissionStatus.Ok),
            InputBackendStatus.NeedsPermission => new PermissionItem("input", title, input.StatusMessage ?? "Needs permission.", PermissionStatus.Required, InputActionText()),
            _ => new PermissionItem("input", title, input.StatusMessage ?? "Not running.", PermissionStatus.Required),
        };
    }

    private string? InputActionText()
    {
        if (IsLinux && host.Services.Input.Name == "Direct input")
        {
            return "Grant access";
        }

        return IsMacOS ? "Open settings" : null;
    }

    private PermissionItem OverlayPermission()
    {
        var overlay = host.Services.Overlay;
        return overlay is { IsSupported: true }
            ? new PermissionItem("overlay", "Overlay", "The always-on-top overlay is available.", PermissionStatus.Ok)
            : new PermissionItem("overlay", "Overlay", overlay?.UnsupportedReason ?? "Not available on this desktop.", PermissionStatus.Info);
    }

    private PermissionItem OpenRgbPermission()
    {
        var openRgb = host.Services.Lighting.FirstOrDefault(l => l.Kind == "OpenRGB");
        return openRgb is { IsAvailable: true }
            ? new PermissionItem("openrgb", "OpenRGB", "Connected to the OpenRGB SDK server.", PermissionStatus.Ok)
            : new PermissionItem("openrgb", "OpenRGB", "Start OpenRGB with its SDK server enabled to use RGB lighting actions.", PermissionStatus.Info, "Get OpenRGB");
    }
}