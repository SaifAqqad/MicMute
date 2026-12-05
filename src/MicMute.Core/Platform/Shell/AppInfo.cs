using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Shell;

public sealed record AppInfo(string ProcessName, int ProcessId)
{
    public string? Path { get; init; }

    public string? Title { get; init; }

    /// <summary>File description (Windows) / bundle name (macOS) / desktop-file Name (Linux).</summary>
    public string? Description { get; init; }

    /// <summary>macOS bundle ID, Wayland app_id or desktop-file ID.</summary>
    public string? AppId { get; init; }

    public bool IsElevated { get; init; }

    public bool Matches(AppMatcher matcher) =>
        matcher.IsMatch(ProcessName) || matcher.IsMatch(AppId) || matcher.IsMatch(System.IO.Path.GetFileName(Path));
}