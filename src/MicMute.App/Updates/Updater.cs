using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
using System.Text.Json;
using Velopack;
using Velopack.Sources;

namespace MicMute.App.Updates;

/// <summary>
/// Finds and installs new MicMute releases from GitHub. Installs made by MicMute's setup (Velopack)
/// update themselves; portable zips and package-manager installs only learn that a release exists.
/// The Microsoft Store build looks for nothing: the Store updates it.
/// </summary>
internal sealed class Updater
{
    private const string Source = "Updater";
    private const string RepoUrl = "https://github.com/SaifAqqad/MicMute";
    private const string ReleasesApi = "https://api.github.com/repos/SaifAqqad/MicMute/releases";

    private readonly UpdateManager? _manager;
    private readonly bool _includePrereleases;
    private UpdateInfo? _available;

    /// <param name="storePageUrl">The Microsoft Store page when the Store installed MicMute.</param>
    public Updater(string currentVersion, string? storePageUrl = null)
    {
        CurrentVersion = currentVersion;
        StorePageUrl = storePageUrl;
        _includePrereleases = currentVersion.Contains('-');
        if (storePageUrl is not null)
        {
            return;
        }

        try
        {
            var manager = new UpdateManager(new GithubSource(RepoUrl, null, _includePrereleases, null));
            _manager = manager.IsInstalled ? manager : null;
        }
        catch (Exception ex)
        {
            Log.Debug(Source, $"Self-update unavailable: {ex.Message}");
        }
    }

    public string CurrentVersion { get; }

    /// <summary>Set when the Microsoft Store installed MicMute and keeps it up to date.</summary>
    public string? StorePageUrl { get; }

    /// <summary>True when MicMute can download and install updates itself.</summary>
    public bool CanSelfUpdate => _manager is not null;

    /// <summary>True when an update is downloaded and installs on the next start.</summary>
    public bool IsDownloaded => _manager?.UpdatePendingRestart is not null;

    /// <returns>The newer version, or null when MicMute is up to date.</returns>
    public async Task<string?> CheckAsync()
    {
        if (StorePageUrl is not null)
        {
            return null;
        }

        if (_manager is null)
        {
            var latest = await LatestReleaseAsync();
            return latest is not null && IsNewer(latest, CurrentVersion) ? latest : null;
        }

        _available = await _manager.CheckForUpdatesAsync();
        return _available?.TargetFullRelease.Version.ToString();
    }

    /// <summary>Downloads the update found by <see cref="CheckAsync"/>; it then installs on the next start.</summary>
    public async Task DownloadAsync(Action<int>? progress = null, CancellationToken cancellationToken = default)
    {
        if (_manager is null || _available is null)
        {
            throw new InvalidOperationException(Localizer.Current.Get(StringsKeys.update_nothingToDownload));
        }

        await _manager.DownloadUpdatesAsync(_available, progress, cancellationToken);
    }

    /// <summary>Exits, installs the downloaded update and starts the new version.</summary>
    public void InstallAndRestart()
    {
        if (_manager?.UpdatePendingRestart is not { } update)
        {
            throw new InvalidOperationException(Localizer.Current.Get(StringsKeys.update_notDownloaded));
        }

        Log.Info(Source, $"Installing MicMute {update.Version} and restarting");
        _manager.ApplyUpdatesAndRestart(update, ["--background"]);
    }

    public static bool IsNewer(string latest, string current) =>
        SemanticVersion.TryParse(latest, out var a) && SemanticVersion.TryParse(current, out var b) && a.CompareTo(b) > 0;

    /// <summary>The newest release tag; prereleases count when this build is one.</summary>
    private async Task<string?> LatestReleaseAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MicMute");
        var url = _includePrereleases ? $"{ReleasesApi}?per_page=1" : $"{ReleasesApi}/latest";
        using var json = JsonDocument.Parse(await http.GetStringAsync(url));
        var release = json.RootElement.ValueKind == JsonValueKind.Array
            ? json.RootElement.EnumerateArray().FirstOrDefault()
            : json.RootElement;
        return release.ValueKind == JsonValueKind.Object && release.TryGetProperty("tag_name", out var tag)
            ? tag.GetString()?.TrimStart('v')
            : null;
    }
}