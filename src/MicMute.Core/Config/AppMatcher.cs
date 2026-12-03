using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>Matches a running app by executable name, bundle ID, Wayland app_id or desktop-file ID.</summary>
public sealed class AppMatcher
{
    public string Match { get; set; } = string.Empty;

    public AppMatcher()
    {
    }

    public AppMatcher(string match) => Match = match;

    /// <summary>
    /// Case-insensitive match. A trailing ".exe" is ignored on both sides so configs migrated
    /// from Windows ("firefox.exe") also match on macOS/Linux ("firefox").
    /// </summary>
    public bool IsMatch(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(Match))
        {
            return false;
        }

        return string.Equals(Strip(candidate), Strip(Match), StringComparison.OrdinalIgnoreCase);

        static string Strip(string value)
        {
            value = value.Trim();
            return value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;
        }
    }

    public override string ToString() => Match;
}