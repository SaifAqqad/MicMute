using MicMute.Core.Diagnostics;

namespace MicMute.Platform.Linux.Shell;

/// <summary>
/// Keeps the version right in menu entries that AppImage managers wrote for MicMute's AppImage.
/// They read the version when they install or update the file, but MicMute's own updates replace
/// the file without them, so they would go on showing the old one.
/// </summary>
public static class AppImageMenuEntry
{
    private const string Source = "AppImage";
    private const string SectionHeader = "[Desktop Entry]";
    private const string VersionKey = "X-AppImage-Version";

    /// <summary>The user's menu entries: $XDG_DATA_HOME/applications.</summary>
    public static string ApplicationsDirectory => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } data ? data : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share"),
        "applications");

    /// <summary>Corrects the version in each entry that starts <paramref name="appImage"/>.</summary>
    /// <returns>How many entries changed.</returns>
    public static int SyncVersion(string appImage, string version, string? applicationsDirectory = null)
    {
        var directory = applicationsDirectory ?? ApplicationsDirectory;
        if (!Directory.Exists(directory))
        {
            return 0;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(directory, "*.desktop");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Debug(Source, $"Can't read {directory}: {ex.Message}");
            return 0;
        }

        var changed = 0;
        foreach (var file in files)
        {
            try
            {
                if (WithVersion(File.ReadAllText(file), appImage, version) is not { } updated)
                {
                    continue;
                }

                // Written beside it and moved over it, so a menu never reads half an entry.
                var temporary = file + ".micmute-tmp";
                File.WriteAllText(temporary, updated);
                File.Move(temporary, file, overwrite: true);
                Log.Info(Source, $"Set the version in {file} to {version}");
                changed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Debug(Source, $"Can't update {file}: {ex.Message}");
            }
        }

        return changed;
    }

    /// <summary>
    /// The entry with <see cref="VersionKey"/> set to <paramref name="version"/>, and the old version
    /// in its comment replaced too; null when the entry doesn't start <paramref name="appImage"/>,
    /// has no version to correct, or already has this one.
    /// </summary>
    public static string? WithVersion(string text, string appImage, string version)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        var start = Array.FindIndex(lines, line => line.Trim() == SectionHeader);
        if (start < 0)
        {
            return null;
        }

        var end = Array.FindIndex(lines, start + 1, line => line.TrimStart().StartsWith('['));
        if (end < 0)
        {
            end = lines.Length;
        }

        string? oldVersion = null;
        var versionLine = -1;
        var launchesIt = false;
        for (var i = start + 1; i < end; i++)
        {
            if (Split(lines[i]) is not var (key, value))
            {
                continue;
            }

            if (key is "Exec" or "TryExec" && Mentions(value, appImage))
            {
                launchesIt = true;
            }
            else if (key == VersionKey)
            {
                versionLine = i;
                oldVersion = value;
            }
        }

        if (!launchesIt || versionLine < 0 || oldVersion == version)
        {
            return null;
        }

        lines[versionLine] = $"{VersionKey}={version}";
        for (var i = start + 1; i < end; i++)
        {
            if (oldVersion is { Length: > 0 } && Split(lines[i]) is var (key, _) && (key == "Comment" || key.StartsWith("Comment[", StringComparison.Ordinal)))
            {
                lines[i] = lines[i].Replace(oldVersion, version, StringComparison.Ordinal);
            }
        }

        return string.Join(newline, lines);
    }

    private static (string Key, string Value)? Split(string line)
    {
        var equals = line.IndexOf('=');
        return equals <= 0 || line.TrimStart().StartsWith('#') ? null : (line[..equals].Trim(), line[(equals + 1)..].Trim());
    }

    /// <summary>The path appears as a whole word of the command (bare or quoted), not as part of a longer one.</summary>
    private static bool Mentions(string command, string path)
    {
        for (var at = command.IndexOf(path, StringComparison.Ordinal); at >= 0; at = command.IndexOf(path, at + 1, StringComparison.Ordinal))
        {
            var before = at == 0 ? ' ' : command[at - 1];
            var after = at + path.Length == command.Length ? ' ' : command[at + path.Length];
            if (before is ' ' or '"' or '\'' or '=' && after is ' ' or '"' or '\'')
            {
                return true;
            }
        }

        return false;
    }
}