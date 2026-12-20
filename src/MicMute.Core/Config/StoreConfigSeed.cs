namespace MicMute.Core.Config;

/// <summary>
/// The Store build's first start: copies the settings of a setup install (config.json and its custom
/// sounds and icons) into the package's own folder, so switching to the Store keeps them. It copies
/// and never moves or edits the originals, so the setup install keeps working as before.
/// </summary>
public static class StoreConfigSeed
{
    private static readonly string[] AssetFolders = ["sounds", "icons"];

    /// <returns>True when it copied a config; false when there was one already or nothing to copy.</returns>
    public static bool CopyIfMissing(string sourceDirectory, AppPaths paths)
    {
        var source = Path.Combine(sourceDirectory, AppPaths.ConfigFileName);
        if (File.Exists(paths.ConfigFile) || !File.Exists(source)
            || Path.GetFullPath(sourceDirectory) == Path.GetFullPath(paths.ConfigDirectory))
        {
            return false;
        }

        Directory.CreateDirectory(paths.ConfigDirectory);
        foreach (var folder in AssetFolders)
        {
            CopyFolder(Path.Combine(sourceDirectory, folder), Path.Combine(paths.ConfigDirectory, folder));
        }

        // Last, so an interrupted copy is retried on the next start.
        File.Copy(source, paths.ConfigFile);
        return true;
    }

    private static void CopyFolder(string from, string to)
    {
        if (!Directory.Exists(from))
        {
            return;
        }

        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
        {
            var target = Path.Combine(to, Path.GetFileName(file));
            if (!File.Exists(target))
            {
                File.Copy(file, target);
            }
        }
    }
}