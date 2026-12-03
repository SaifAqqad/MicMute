using MicMute.Core.Platform;
using System.Reflection;

namespace MicMute.Core.Resources;

/// <summary>Sounds and icons shipped with MicMute (the same assets as v1).</summary>
public static class BuiltInResources
{
    private static readonly Assembly ResourceAssembly = typeof(BuiltInResources).Assembly;

    public static string SoundName(SoundKind kind) => kind switch
    {
        SoundKind.Mute => "mute",
        SoundKind.Unmute => "unmute",
        SoundKind.PttOn => "ptt_on",
        SoundKind.PttOff => "ptt_off",
        _ => "mute",
    };

    public static Stream OpenSound(SoundKind kind) => Open($"Sounds/{SoundName(kind)}.wav");

    public static byte[] ReadSound(SoundKind kind)
    {
        using var stream = OpenSound(kind);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>Icon files: app.ico, app.png, tray_{muted|online}_{white|black}.ico, overlay_{muted|online}_{white|black}.ico.</summary>
    public static Stream OpenIcon(string fileName) => Open($"Icons/{fileName}");

    private static Stream Open(string path) =>
        ResourceAssembly.GetManifestResourceStream("MicMute." + path.Replace('/', Path.DirectorySeparatorChar))
        ?? ResourceAssembly.GetManifestResourceStream("MicMute." + path)
        ?? throw new FileNotFoundException($"Missing built-in resource {path}");

    /// <summary>Finds a custom file named <paramref name="baseName"/> with one of the extensions in the given folders (v1 custom sounds/icons).</summary>
    public static string? FindCustomFile(IEnumerable<string> directories, string baseName, params string[] extensions)
    {
        foreach (var dir in directories)
        {
            foreach (var ext in extensions)
            {
                var path = Path.Combine(dir, baseName + ext);
                if (File.Exists(path))
                {
                    return path;
                }
            }
        }
        return null;
    }
}