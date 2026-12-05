using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Shell;

public interface IAutostartService
{
    bool IsEnabled { get; }

    bool SupportsElevated { get; }

    bool IsElevated { get; }

    /// <returns>Error message, or null on success.</returns>
    string? SetEnabled(bool enabled, bool elevated, string arguments);
}