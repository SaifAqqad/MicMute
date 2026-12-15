using MicMute.Core.Resources;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Shell;

/// <summary>Extracts embedded icons to a cache folder so Win32 can load them by path.</summary>
[SupportedOSPlatform("windows")]
internal static class IconCache
{
    private static readonly string CacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MicMute", "icons");

    public static string Extract(string fileName)
    {
        var path = Path.Combine(CacheDirectory, fileName);
        if (File.Exists(path))
        {
            return path;
        }

        Directory.CreateDirectory(CacheDirectory);
        using var source = BuiltInResources.OpenIcon(fileName);
        using var target = File.Create(path);
        source.CopyTo(target);
        return path;
    }
}