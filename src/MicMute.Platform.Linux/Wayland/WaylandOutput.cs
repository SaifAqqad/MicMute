using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Shell;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>A monitor as <c>wl_output</c> and <c>zxdg_output_v1</c> describe it, in logical (scaled) pixels.</summary>
internal sealed class WaylandOutput(uint registryName)
{
    private DisplayIdentity? _identity;

    public uint RegistryName { get; } = registryName;

    public WaylandProxy? Proxy { get; set; }

    public WaylandProxy? XdgOutput { get; set; }

    /// <summary>Connector name such as "DP-1", the same name X11 and GNOME use for the display.</summary>
    public string? Name { get; set; }

    /// <summary>What saved positions know the display by; null until the compositor has named it.</summary>
    public DisplayIdentity? Identity => _identity ??= Name is null ? null : LinuxDisplays.Identify(Name);

    public int X { get; set; }

    public int Y { get; set; }

    /// <summary>From xdg-output; without it the size is worked out from the mode, scale and transform.</summary>
    public bool HasLogicalLayout { get; set; }

    public int LogicalWidth { get; set; }

    public int LogicalHeight { get; set; }

    public int ModeWidth { get; set; }

    public int ModeHeight { get; set; }

    /// <summary>wl_output.transform; odd values are rotated by 90 or 270 degrees.</summary>
    public int Transform { get; set; }

    /// <summary>Integer buffer scale (fractional scales round up).</summary>
    public int Scale { get; set; } = 1;

    public int Width => HasLogicalLayout && LogicalWidth > 0 ? LogicalWidth : (Transform % 2 == 1 ? ModeHeight : ModeWidth) / Math.Max(1, Scale);

    public int Height => HasLogicalLayout && LogicalHeight > 0 ? LogicalHeight : (Transform % 2 == 1 ? ModeWidth : ModeHeight) / Math.Max(1, Scale);

    public bool Contains(double x, double y) => HasLogicalLayout && x >= X && y >= Y && x < X + Width && y < Y + Height;
}