using MicMute.Core.Diagnostics;
using MicMute.Platform.Linux.Shell;
using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;

namespace MicMute.Platform.Linux.Gnome;

/// <summary>
/// Installs the copy of the extension that ships inside the app into the user's extension folder,
/// for people who'd rather not install it from extensions.gnome.org. GNOME Shell only looks for new
/// extensions when it starts, and on Wayland it can't restart without ending the session, so a copy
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
    public static bool CanInstallLocally => !LinuxSession.IsFlatpak && BundledFiles().Any();

    /// <summary>Whether any copy of the extension is on disk (user folder, or a system one from a package).</summary>
    public static bool IsInstalled =>
        DataDirectories().Any(d => File.Exists(Path.Combine(d, "gnome-shell", "extensions", Uuid, "metadata.json")));

    private static string UserDirectory => Path.Combine(DataDirectories().First(), "gnome-shell", "extensions", Uuid);

    /// <summary>Copies the bundled extension into the user's extension folder and marks it enabled.</summary>
    /// <returns>True when GNOME Shell turned it on right away; false when it starts at the next login.</returns>
    public static async Task<bool> InstallLocallyAsync()
    {
        WriteBundledFiles(UserDirectory);
        Log.Info("Gnome", $"Installed the GNOME Shell extension to {UserDirectory}");

        // Only works when the Shell already knows the extension (a reinstall, or a system copy exists).
        try
        {
            if (await EnableAsync().ConfigureAwait(false))
            {
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Debug("Gnome", $"EnableExtension failed: {ex.Message}");
        }

        // Otherwise list it as enabled, so GNOME Shell starts it when it loads extensions at login.
        await UpdateExtensionListAsync("enabled-extensions", add: true).ConfigureAwait(false);
        await UpdateExtensionListAsync("disabled-extensions", add: false).ConfigureAwait(false);
        IsPendingLogin = true;
        return false;
    }

    /// <summary>
    /// After an app update, rewrites a copy MicMute installed if the bundled files changed. Like any
    /// extension update, the new code runs from the next login.
    /// </summary>
    public static void RefreshLocalInstall()
    {
        var directory = UserDirectory;
        if (!File.Exists(Path.Combine(directory, MarkerFile)) || !IsOutdated(directory))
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
        var staging = directory + ".new";
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, recursive: true);
        }

        foreach (var resource in BundledFiles())
        {
            var path = Path.Combine(staging, RelativePath(resource));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, ReadResource(assembly, resource));
        }

        File.WriteAllText(Path.Combine(staging, MarkerFile), string.Empty);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        Directory.Move(staging, directory);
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
    private static async Task UpdateExtensionListAsync(string key, bool add)
    {
        var current = await RunGSettingsAsync("get", "org.gnome.shell", key).ConfigureAwait(false);
        if (current is null)
        {
            return;
        }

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

        await RunGSettingsAsync("set", "org.gnome.shell", key, $"[{string.Join(", ", uuids.Select(u => $"'{u}'"))}]").ConfigureAwait(false);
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