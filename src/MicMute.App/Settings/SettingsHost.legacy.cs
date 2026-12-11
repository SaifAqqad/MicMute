using MicMute.App.ViewModels;
using MicMute.Platform.Windows.Shell;
using System.Runtime.Versioning;

namespace MicMute.App.Settings;

/// <summary>MicMute 1.x left running or starting at sign-in, for the setup after an import (Windows).</summary>
internal sealed partial class SettingsHost
{
    public Task<LegacyAppStatus> GetLegacyAppAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            return Task.Run(FindLegacyApp);
        }

        return Task.FromResult(default(LegacyAppStatus));
    }

    public Task<string?> RetireLegacyAppAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            return Task.Run(LegacyMicMute.Retire);
        }

        return Task.FromResult<string?>(null);
    }

    [SupportedOSPlatform("windows")]
    private static LegacyAppStatus FindLegacyApp() => new(LegacyMicMute.IsRunning(), LegacyMicMute.StartsAtSignIn());
}