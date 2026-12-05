using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.MacOS.Native;
using RentADeveloper.ResXLocalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.MacOS.Native.ObjC;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>Login item through SMAppService (macOS 13+); shows in System Settings ▸ General ▸ Login Items.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacAutostart : IAutostartService
{
    private static nint Service => Send(Class("SMAppService"), Sel("mainAppService"));

    public bool IsEnabled => Service != 0 && SendInt(Service, Sel("status")) == 1; // SMAppServiceStatusEnabled

    public bool SupportsElevated => false;

    public bool IsElevated => false;

    public unsafe string? SetEnabled(bool enabled, bool elevated, string arguments)
    {
        if (Service == 0)
        {
            return Localizer.Current.Get(StringsKeys.general_autostartNeedsMacOS13);
        }

        nint error = 0;
        var ok = SendBool(Service, Sel(enabled ? "registerAndReturnError:" : "unregisterAndReturnError:"), (nint)(&error));
        return ok ? null : FromNSString(Send(error, Sel("localizedDescription"))) ?? "SMAppService failed";
    }
}