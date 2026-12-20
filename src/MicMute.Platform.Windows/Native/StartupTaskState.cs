namespace MicMute.Platform.Windows.Native;

/// <summary>Windows.ApplicationModel.StartupTaskState.</summary>
internal enum StartupTaskState
{
    Disabled = 0,
    DisabledByUser = 1,
    Enabled = 2,
    DisabledByPolicy = 3,
    EnabledByPolicy = 4,
}