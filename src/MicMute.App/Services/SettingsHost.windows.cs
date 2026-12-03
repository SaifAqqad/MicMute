using MicMute.App.ViewModels;
using MicMute.Integrations.Voicemeeter;
using MicMute.Platform.Windows.Shell;
using System.Runtime.Versioning;

namespace MicMute.App.Services;

/// <summary>Windows rows of the Permissions page: elevation, Voicemeeter and Aura Sync.</summary>
internal sealed partial class SettingsHost
{
    [SupportedOSPlatform("windows")]
    private void AddWindowsPermissions(List<PermissionItem> items)
    {
        var elevated = WindowsAutostart.IsProcessElevated();
        items.Add(new PermissionItem("admin", "Administrator apps",
            elevated ? "MicMute runs as administrator, so hotkeys work in every app." : "Hotkeys don't reach apps running as administrator. Turn on 'Start as administrator' in General if you need that.",
            elevated ? PermissionStatus.Ok : PermissionStatus.Info));

        var voicemeeter = VoicemeeterRemote.FindDll(host.Service.Config.Integrations.Voicemeeter.Path);
        items.Add(voicemeeter is null
            ? new PermissionItem("voicemeeter", "Voicemeeter", "Voicemeeter isn't installed.", PermissionStatus.Info)
            : new PermissionItem("voicemeeter", "Voicemeeter", $"Found at {Path.GetDirectoryName(voicemeeter)}.", PermissionStatus.Ok));

        var aura = host.Services.Lighting.FirstOrDefault(l => l.Kind == "AuraSync");
        items.Add(aura is { IsAvailable: true }
            ? new PermissionItem("aura", "ASUS Aura Sync", "The Aura SDK (Armoury Crate) is installed.", PermissionStatus.Ok)
            : new PermissionItem("aura", "ASUS Aura Sync", "Install Armoury Crate for Aura Sync actions, or use OpenRGB.", PermissionStatus.Info));
    }
}