namespace MicMute.Core.Migration;

/// <summary>Finds MicMute 1.x config files on first run so they can be imported automatically.</summary>
public static class LegacyConfigLocator
{
    /// <summary>
    /// Candidate legacy config paths, most likely first. <paramref name="extraDirectories"/> lets the
    /// platform add folders it discovered (e.g. the folder of the exe referenced by v1's scheduled task
    /// or Startup-folder shortcut on Windows).
    /// </summary>
    public static IEnumerable<string> FindCandidates(IEnumerable<string>? extraDirectories = null)
    {
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var dir in Directories(extraDirectories))
        {
            foreach (var name in new[] { "config.json", "config.ini" })
            {
                string path;
                try
                {
                    path = Path.GetFullPath(Path.Combine(dir, name));
                }
                catch (ArgumentException)
                {
                    continue;
                }
                if (seen.Add(path) && File.Exists(path))
                {
                    yield return path;
                }
            }
        }
    }

    private static IEnumerable<string> Directories(IEnumerable<string>? extraDirectories)
    {
        if (extraDirectories is not null)
        {
            foreach (var dir in extraDirectories)
            {
                yield return dir;
            }
        }

        if (!OperatingSystem.IsWindows())
        {
            yield break;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var scoop = Environment.GetEnvironmentVariable("SCOOP");
        if (!string.IsNullOrEmpty(scoop))
        {
            yield return Path.Combine(scoop, "persist", "micmute");
        }

        yield return Path.Combine(home, "scoop", "persist", "micmute");
        var globalScoop = Environment.GetEnvironmentVariable("SCOOP_GLOBAL");
        if (!string.IsNullOrEmpty(globalScoop))
        {
            yield return Path.Combine(globalScoop, "persist", "micmute");
        }
    }
}