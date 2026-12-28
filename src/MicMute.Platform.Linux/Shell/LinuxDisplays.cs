using MicMute.Core.Platform.Shell;
using System.Runtime.Versioning;

namespace MicMute.Platform.Linux.Shell;

/// <summary>
/// Tells displays apart by the EDID the kernel keeps for each connector, since docks can give a monitor
/// another connector each time. Readable by every user.
/// </summary>
[SupportedOSPlatform("linux")]
public static class LinuxDisplays
{
    private const string Connectors = "/sys/class/drm";
    private const string Card = "card";

    /// <summary>The connected displays that have an EDID.</summary>
    public static List<DisplayIdentity> All(string root = Connectors)
    {
        var displays = Read(root);
        return [.. displays.Where(d => displays.Count(o => o.Connector == d.Connector) == 1).Select(d => d.Edid.Identify(d.Connector, d.Connector))];
    }

    /// <summary>
    /// The display on a connector as Wayland or X11 names it. Known only by that name when there's no
    /// EDID to be found: virtual displays, and X11 drivers with connector names of their own.
    /// </summary>
    public static DisplayIdentity Identify(string connector, string root = Connectors)
    {
        // Xorg's own driver shortens HDMI-A-1.
        var kernelName = connector.StartsWith("HDMI-", StringComparison.Ordinal) && int.TryParse(connector.AsSpan(5), out var number) ? $"HDMI-A-{number}" : connector;
        var matches = Read(root).FindAll(d => d.Connector == connector || d.Connector == kernelName);

        // Two graphics cards can both have a DP-1.
        return matches.Count == 1 ? matches[0].Edid.Identify(matches[0].Connector, connector) : new DisplayIdentity(connector, connector);
    }

    private static List<(string Connector, MonitorEdid Edid)> Read(string root)
    {
        var result = new List<(string Connector, MonitorEdid Edid)>();
        try
        {
            foreach (var directory in Directory.EnumerateFileSystemEntries(root, $"{Card}*-*").Order(StringComparer.Ordinal))
            {
                var name = Path.GetFileName(directory);
                var file = Path.Combine(directory, "edid"); // empty while nothing is connected
                if (File.Exists(file) && MonitorEdid.Parse(File.ReadAllBytes(file)) is { } edid)
                {
                    result.Add((name[(name.IndexOf('-') + 1)..], edid));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Containers and other systems without it: displays go by their connector.
        }

        return result;
    }
}