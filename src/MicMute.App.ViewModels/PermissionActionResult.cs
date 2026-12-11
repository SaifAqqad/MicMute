using MicMute.Core.Config;

namespace MicMute.App.ViewModels;

/// <summary>What a Permissions page action did, shown under the row whose button ran it.</summary>
/// <param name="Message">What happened, or why it didn't; null shows nothing.</param>
/// <param name="Backend">
/// A hotkey method to switch to now that it's allowed, or null. The settings window applies it to
/// its own copy of the config, so its next save doesn't switch back.
/// </param>
public sealed record PermissionActionResult(string? Message = null, bool IsError = false, LinuxHotkeyBackend? Backend = null)
{
    public static readonly PermissionActionResult None = new();

    public static PermissionActionResult Done(string message) => new(message);

    public static PermissionActionResult Failed(string message) => new(message, IsError: true);
}