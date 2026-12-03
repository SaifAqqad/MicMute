using MicMute.Core.Diagnostics;
using System.Text.Json;

namespace MicMute.App.Services;

/// <summary>Checking GitHub releases for a newer MicMute.</summary>
internal sealed partial class AppHost
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/SaifAqqad/MicMute/releases/latest";

    public static async Task<string?> LatestVersionAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MicMute");
        using var release = JsonDocument.Parse(await http.GetStringAsync(LatestReleaseUrl));
        return release.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v');
    }

    public static bool IsNewer(string latest, string current) =>
        Version.TryParse(latest.Split('-')[0], out var a) && Version.TryParse(current.Split('-')[0], out var b) && a > b;

    private async Task CheckForUpdatesInBackgroundAsync()
    {
        try
        {
            if (await LatestVersionAsync() is { } latest && IsNewer(latest, AppEntry.Version))
            {
                _platform.Notifications?.Notify("MicMute", $"MicMute {latest} is available. Open Settings ▸ About to update.");
            }
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"Update check failed: {ex.Message}");
        }
    }
}