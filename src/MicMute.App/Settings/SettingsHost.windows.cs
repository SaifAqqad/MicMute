using MicMute.App.ViewModels;
using MicMute.Core.Localization;
using MicMute.Integrations.Voicemeeter;
using MicMute.Platform.Windows.Shell;
using RentADeveloper.ResXLocalization;
using System.Runtime.Versioning;

namespace MicMute.App.Settings;

/// <summary>Windows rows of the Permissions page: elevation, Voicemeeter and Aura Sync.</summary>
internal sealed partial class SettingsHost
{
    [SupportedOSPlatform("windows")]
    private void AddWindowsPermissions(List<PermissionItem> items)
    {
        var elevated = WindowsAutostart.IsProcessElevated();
        items.Add(new PermissionItem("admin", Localizer.Current.Get(StringsKeys.permissions_admin),
            Localizer.Current.Get(elevated ? StringsKeys.permissions_admin_ok : StringsKeys.permissions_admin_missing),
            elevated ? PermissionStatus.Ok : PermissionStatus.Info));

        var voicemeeter = VoicemeeterRemote.FindDll(host.Service.Config.Integrations.Voicemeeter.Path);
        items.Add(voicemeeter is null
            ? new PermissionItem("voicemeeter", "Voicemeeter", Localizer.Current.Get(StringsKeys.permissions_voicemeeter_missing), PermissionStatus.Info)
            : new PermissionItem("voicemeeter", "Voicemeeter", Localizer.Current.Get(StringsKeys.permissions_voicemeeter_ok, MessageArguments.FromValues(Path.GetDirectoryName(voicemeeter))), PermissionStatus.Ok));

        var aura = host.Services.Lighting.FirstOrDefault(l => l.Kind == "AuraSync");
        items.Add(aura is { IsAvailable: true }
            ? new PermissionItem("aura", "ASUS Aura Sync", Localizer.Current.Get(StringsKeys.permissions_aura_ok), PermissionStatus.Ok)
            : new PermissionItem("aura", "ASUS Aura Sync", Localizer.Current.Get(StringsKeys.permissions_aura_missing), PermissionStatus.Info));
    }
}