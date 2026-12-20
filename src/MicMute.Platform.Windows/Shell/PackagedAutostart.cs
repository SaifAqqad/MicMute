using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Windows.Native;
using RentADeveloper.ResXLocalization;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Shell;

/// <summary>
/// Start on boot for the Store build: the package's startup task, which Task Manager ▸ Startup apps
/// lists. A packaged app's writes to the Run key go to a private copy of the registry that Windows
/// never reads at sign-in, so <see cref="WindowsAutostart"/> can't work there. A startup task can't
/// run as administrator, so that option is hidden. The manifest passes --background to it.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PackagedAutostart : IAutostartService
{
    /// <summary>The TaskId of the startup task in the package manifest.</summary>
    public const string TaskId = "MicMute";

    public bool IsEnabled
    {
        get
        {
            try
            {
                return StartupTasks.GetState(TaskId) is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
            }
            catch (Exception ex)
            {
                Log.Warn("Autostart", $"Couldn't read the startup task: {ex.Message}");
                return false;
            }
        }
    }

    public bool SupportsElevated => false;

    public bool IsElevated => false;

    public string? SetEnabled(bool enabled, bool elevated, string arguments)
    {
        try
        {
            if (!enabled)
            {
                StartupTasks.Disable(TaskId);
                return null;
            }

            return StartupTasks.RequestEnable(TaskId) switch
            {
                StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy => null,
                // Only the user can undo their own choice in Task Manager; Windows ignores the request.
                StartupTaskState.DisabledByUser => Localizer.Current.Get(StringsKeys.general_autostartDisabledByUser),
                _ => Localizer.Current.Get(StringsKeys.general_autostartDisabledByPolicy),
            };
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}