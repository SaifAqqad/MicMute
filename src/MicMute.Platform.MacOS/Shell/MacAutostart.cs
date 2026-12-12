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
    private const string ServiceManagement = "/System/Library/Frameworks/ServiceManagement.framework/ServiceManagement";
    private const long StatusEnabled = 1;
    private const long StatusRequiresApproval = 2;

    /// <summary>Nothing else MicMute uses loads this framework, and its classes don't exist until it is.</summary>
    private static readonly bool IsLoaded = NativeLibrary.TryLoad(ServiceManagement, out _);

    private static nint Service => !IsLoaded ? 0 : Send(Class("SMAppService"), Sel("mainAppService"));

    public bool IsEnabled => Service != 0 && SendInt(Service, Sel("status")) == StatusEnabled;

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
        if (enabled && SendInt(Service, Sel("status")) == StatusRequiresApproval)
        {
            // The user turned it off in System Settings before, and only they can turn it on again there.
            Send(Class("SMAppService"), Sel("openSystemSettingsLoginItems"));
        }

        return ok ? null : FromNSString(Send(error, Sel("localizedDescription"))) ?? "SMAppService failed";
    }
}