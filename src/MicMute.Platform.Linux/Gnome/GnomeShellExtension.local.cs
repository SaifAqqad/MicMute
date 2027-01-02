using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Platform.Linux.Shell;
using RentADeveloper.ResXLocalization;
using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;

namespace MicMute.Platform.Linux.Gnome;

/// <summary>
/// GNOME Shell discovers new extensions at login, so a bundled copy
/// installed this way starts after the user logs out and back in.
/// </summary>
public static partial class GnomeShellExtension
{
    private const string ResourcePrefix = "GnomeExtension/";

    // Marks a copy MicMute wrote, so app updates refresh it and leave copies from elsewhere alone.
    private const string MarkerFile = ".installed-by-micmute";

    /// <summary>True after a direct install that GNOME Shell will only pick up at the next login.</summary>
    public static bool IsPendingLogin { get; private set; }

    /// <summary>Direct install writes to the user's data folder, which a Flatpak sandbox can't reach.</summary>
    public static bool CanInstall => !LinuxSession.IsFlatpak && BundledFiles().Any();

    /// <summary>Whether any copy of the extension is on disk (user folder, or a system one from a package).</summary>
    public static bool IsInstalled =>
        DataDirectories().Any(d => File.Exists(Path.Combine(d, "gnome-shell", "extensions", Uuid, "metadata.json")));

    private static string UserDirectory => Path.Combine(DataDirectories().First(), "gnome-shell", "extensions", Uuid);

    /// <summary>Only a user install can opt into updates. System copies belong to the package manager.</summary>
    public static bool CanManageUpdates
    {
        get
        {
            var directory = UserDirectory;
            return CanInstall && File.Exists(Path.Combine(directory, "metadata.json")) && new DirectoryInfo(directory).LinkTarget is null;
        }
    }

    /// <summary>Whether MicMute owns the user copy.</summary>
    public static bool ManagesUpdates => File.Exists(Path.Combine(UserDirectory, MarkerFile));

    /// <summary>Adopts the user copy without changing GNOME's enabled list. Returns true if a reload is needed.</summary>
    public static bool EnableUpdates()
    {
        if (!CanManageUpdates)
        {
            throw new InvalidOperationException("No writable user installation found.");
        }

        var directory = UserDirectory;
        if (IsOutdated(directory))
        {
            WriteBundledFiles(directory);
            return true;
        }

        File.WriteAllText(Path.Combine(directory, MarkerFile), string.Empty);
        return false;
    }

    /// <summary>Copies the bundled extension into the user's extension folder and turns it on.</summary>
    /// <returns>True when GNOME Shell turned it on right away; false when it starts at the next login.</returns>
    public static Task<bool> InstallAsync()
    {
        WriteBundledFiles(UserDirectory);
        Log.Info("Gnome", $"Installed the GNOME Shell extension to {UserDirectory}");
        return TurnOnAsync();
    }

    /// <summary>
    /// After an app update, rewrites a copy MicMute installed if the bundled files changed. Like any
    /// extension update, the new code runs from the next login.
    /// </summary>
    public static void RefreshLocalInstall()
    {
        var directory = UserDirectory;
        if (!CanManageUpdates || !ManagesUpdates || !IsOutdated(directory))
        {
            return;
        }

        try
        {
            WriteBundledFiles(directory);
            Log.Info("Gnome", "Updated the GNOME Shell extension; the new version runs after the next login");
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Couldn't update the GNOME Shell extension: {ex.Message}");
        }
    }

    private static IEnumerable<string> BundledFiles() =>
        typeof(GnomeShellExtension).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal));

    private static string RelativePath(string resource) =>
        resource[ResourcePrefix.Length..].Replace('\\', '/');

    private static bool IsOutdated(string directory)
    {
        var assembly = typeof(GnomeShellExtension).Assembly;
        foreach (var resource in BundledFiles())
        {
            var path = Path.Combine(directory, RelativePath(resource));
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(ReadResource(assembly, resource)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Writes the files next to the target, then swaps them in, so a failure leaves the old copy whole.</summary>
    private static void WriteBundledFiles(string directory)
    {
        var assembly = typeof(GnomeShellExtension).Assembly;
        var staging = directory + ".new-" + Guid.NewGuid().ToString("N");
        foreach (var resource in BundledFiles())
        {
            var path = Path.Combine(staging, RelativePath(resource));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, ReadResource(assembly, resource));
        }

        File.WriteAllText(Path.Combine(staging, MarkerFile), string.Empty);
        if (!Directory.Exists(directory))
        {
            Directory.Move(staging, directory);
            return;
        }

        var backup = directory + ".old-" + Guid.NewGuid().ToString("N");
        Directory.Move(directory, backup);
        try
        {
            Directory.Move(staging, directory);
        }
        catch
        {
            Directory.Move(backup, directory);
            throw;
        }

        try
        {
            Directory.Delete(backup, recursive: true);
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Could not remove the previous extension at {backup}: {ex.Message}");
        }
    }

    private static byte[] ReadResource(Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>XDG data folders, the user's first: where GNOME Shell looks for extensions.</summary>
    private static IEnumerable<string> DataDirectories()
    {
        var home = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        yield return string.IsNullOrEmpty(home)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
            : home;

        var dirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");
        foreach (var dir in (string.IsNullOrEmpty(dirs) ? "/usr/local/share:/usr/share" : dirs).Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            yield return dir;
        }
    }

    /// <summary>Adds or removes the extension in one of org.gnome.shell's extension lists, through the gsettings tool.</summary>
    /// <exception cref="InvalidOperationException">gsettings couldn't read or change the list.</exception>
    private static async Task UpdateExtensionListAsync(string key, bool add)
    {
        var current = await RunGSettingsAsync("get", "org.gnome.shell", key).ConfigureAwait(false)
            ?? throw new InvalidOperationException(Localizer.Current.Get(StringsKeys.permissions_gnome_settingsFailed));

        var uuids = QuotedString().Matches(current).Select(m => m.Groups[1].Value).ToList();
        if (uuids.Contains(Uuid) == add)
        {
            return;
        }

        if (add)
        {
            uuids.Add(Uuid);
        }
        else
        {
            uuids.Remove(Uuid);
        }

        if (await RunGSettingsAsync("set", "org.gnome.shell", key, $"[{string.Join(", ", uuids.Select(u => $"'{u}'"))}]").ConfigureAwait(false) is null)
        {
            throw new InvalidOperationException(Localizer.Current.Get(StringsKeys.permissions_gnome_settingsFailed));
        }
    }

    private static async Task<string?> RunGSettingsAsync(params string[] args)
    {
        try
        {
            var info = new ProcessStartInfo("gsettings", args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            using var process = Process.Start(info) ?? throw new InvalidOperationException("Can't start gsettings");
            var output = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
            var error = await process.StandardError.ReadToEndAsync().ConfigureAwait(false);
            await process.WaitForExitAsync().ConfigureAwait(false);
            if (process.ExitCode == 0)
            {
                return output;
            }

            Log.Warn("Gnome", $"gsettings {string.Join(' ', args)} failed: {error.Trim()}");
        }
        catch (Exception ex)
        {
            Log.Warn("Gnome", $"Couldn't run gsettings: {ex.Message}");
        }

        return null;
    }

    // Extension UUIDs can't contain quotes, so the strings in gsettings' "['a', 'b']" output are plain.
    [GeneratedRegex("'([^']*)'")]
    private static partial Regex QuotedString();
}