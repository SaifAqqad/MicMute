using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Native;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Native.Win32;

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