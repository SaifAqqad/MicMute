using MicMute.App.ViewModels;
using MicMute.Core.Platform;

namespace MicMute.App.Services;

internal sealed partial class SettingsHost
{
    public IReadOnlyList<PermissionItem> GetPermissions()
    {
        var items = new List<PermissionItem>();
        var input = host.Services.Input;
        items.Add(input.Status switch
        {
            InputBackendStatus.Running => new PermissionItem("input", $"Hotkeys: {input.Name}", input.StatusMessage ?? "Listening for hotkeys.", PermissionStatus.Ok),
            InputBackendStatus.NeedsPermission => new PermissionItem("input", $"Hotkeys: {input.Name}", input.StatusMessage ?? "Needs permission.", PermissionStatus.Required, InputActionText()),
            _ => new PermissionItem("input", $"Hotkeys: {input.Name}", input.StatusMessage ?? "Not running.", PermissionStatus.Required),
        });

        if (IsLinux)
            AddLinux(items);
        else if (IsMacOS)
            AddMacOS(items);
        else if (IsWindows)
            AddWindows(items);

        var overlay = host.Services.Overlay;
        items.Add(overlay is { IsSupported: true }
            ? new PermissionItem("overlay", "Overlay", "The always-on-top overlay is available.", PermissionStatus.Ok)
            : new PermissionItem("overlay", "Overlay", overlay?.UnsupportedReason ?? "Not available on this desktop.", PermissionStatus.Info));

        var openRgb = host.Services.Lighting.FirstOrDefault(l => l.Kind == "OpenRGB");
        items.Add(openRgb is { IsAvailable: true }
            ? new PermissionItem("openrgb", "OpenRGB", "Connected to the OpenRGB SDK server.", PermissionStatus.Ok)
            : new PermissionItem("openrgb", "OpenRGB", "Start OpenRGB with its SDK server enabled to use RGB lighting actions.", PermissionStatus.Info, "Get OpenRGB"));
        return items;
    }

    private string? InputActionText() =>
        IsLinux && host.Services.Input.Name == "Direct input" ? "Grant access"
        : IsMacOS ? "Open settings"
        : null;

    private void AddLinux(List<PermissionItem> items)
    {
        var evdev = Platform.Linux.Input.EvdevInputBackend.HasAccess();
        items.Add(evdev
            ? new PermissionItem("evdev", "Direct input access", "MicMute can read keyboards and mice, so every hotkey works on Wayland (Settings ▸ General ▸ Hotkey method).", PermissionStatus.Ok)
            : new PermissionItem("evdev", "Direct input access",
                "Lets every hotkey work on Wayland, including single modifiers and mouse buttons. Installs a udev rule (asks for your password); any app you run could then read keystrokes, as on X11.",
                PermissionStatus.Recommended, "Grant access"));

        var tray = host.Services.Tray is { IsAvailable: true };
        items.Add(tray
            ? new PermissionItem("tray", "Tray icon", "Your panel shows MicMute's tray icon.", PermissionStatus.Ok)
            : new PermissionItem("tray", "Tray icon", "No tray host found. On GNOME, install the AppIndicator extension or the MicMute extension.", PermissionStatus.Info));

        if (Platform.Linux.Desktop.LinuxSession.Desktop == Platform.Linux.Desktop.LinuxDesktop.Gnome)
        {
            items.Add(Platform.Linux.Desktop.GnomeShellExtension.IsAvailable
                ? new PermissionItem("gnome-extension", "MicMute GNOME extension", "Native OSD, overlay and app detection are active.", PermissionStatus.Ok)
                : new PermissionItem("gnome-extension", "MicMute GNOME extension",
                    "Adds GNOME's own OSD, an overlay above fullscreen apps and linked-app detection on Wayland.", PermissionStatus.Recommended, "Install"));
        }
    }

    private void AddMacOS(List<PermissionItem> items)
    {
        var listen = Platform.MacOS.Input.EventTapBackend.HasListenAccess();
        var accessibility = Platform.MacOS.Input.EventTapBackend.HasAccessibility();
        items.Add(new PermissionItem("mac-input", "Input Monitoring", "Needed to see hotkeys.", listen ? PermissionStatus.Ok : PermissionStatus.Required, listen ? null : "Allow"));
        items.Add(new PermissionItem("mac-accessibility", "Accessibility", "Needed for hotkeys that block the key from other apps.", accessibility ? PermissionStatus.Ok : PermissionStatus.Recommended, accessibility ? null : "Allow"));
        items.Add(new PermissionItem("mac-meter", "Voice activity indicator", "Not available on macOS yet (it needs microphone access and shows the orange indicator).", PermissionStatus.Info));
        items.Add(new PermissionItem("mac-updates", "After updating MicMute", "MicMute isn't notarized, so macOS asks for these permissions again after each update.", PermissionStatus.Info));
    }

    private void AddWindows(List<PermissionItem> items)
    {
        var elevated = Platform.Windows.Shell.WindowsAutostart.IsProcessElevated();
        items.Add(new PermissionItem("admin", "Administrator apps",
            elevated ? "MicMute runs as administrator, so hotkeys work in every app." : "Hotkeys don't reach apps running as administrator. Turn on 'Start as administrator' in General if you need that.",
            elevated ? PermissionStatus.Ok : PermissionStatus.Info));
        var vm = Integrations.Voicemeeter.VoicemeeterRemote.FindDll(host.Service.Config.Integrations.Voicemeeter.Path);
        items.Add(new PermissionItem("voicemeeter", "Voicemeeter", vm is null ? "Voicemeeter isn't installed." : $"Found at {Path.GetDirectoryName(vm)}.", vm is null ? PermissionStatus.Info : PermissionStatus.Ok));
        var aura = host.Services.Lighting.FirstOrDefault(l => l.Kind == "AuraSync");
        items.Add(new PermissionItem("aura", "ASUS Aura Sync",
            aura is { IsAvailable: true } ? "The Aura SDK (Armoury Crate) is installed." : "Install Armoury Crate for Aura Sync actions, or use OpenRGB.",
            aura is { IsAvailable: true } ? PermissionStatus.Ok : PermissionStatus.Info));
    }

    public async Task RunPermissionActionAsync(string id)
    {
        switch (id)
        {
            case "evdev":
            case "input" when IsLinux:
                var error = await Platform.Linux.Input.DirectInputPermissions.InstallUdevRuleAsync();
                if (error is null)
                {
                    host.Services.Notifications?.Notify("MicMute", "Direct input access granted. Switching hotkeys to Direct input.");
                    var config = Core.Config.ConfigStore.Deserialize(Core.Config.ConfigStore.Serialize(host.Service.Config));
                    config.Hotkeys.LinuxBackend = Core.Config.LinuxHotkeyBackend.Evdev;
                    host.ApplySettings(config);
                }
                else
                {
                    host.Services.Notifications?.Notify("MicMute", error);
                }
                break;
            case "gnome-extension":
                try
                {
                    await Platform.Linux.Desktop.GnomeShellExtension.InstallAsync();
                }
                catch
                {
                    AppHost.OpenPath("https://extensions.gnome.org/");
                }
                break;
            case "mac-input":
            case "input" when IsMacOS:
                Platform.MacOS.Input.EventTapBackend.RequestAccess(blocking: false);
                break;
            case "mac-accessibility":
                Platform.MacOS.Input.EventTapBackend.RequestAccess(blocking: true);
                break;
            case "openrgb":
                AppHost.OpenPath("https://openrgb.org/");
                break;
        }
    }
}
