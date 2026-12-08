using MicMute.Core.Config;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>What <see cref="WaylandOverlaySurface"/> should show: a rendered image and where to put it.</summary>
public sealed class WaylandOverlayFrame
{
    /// <summary>Premultiplied BGRA (wl_shm ARGB8888), <see cref="PixelWidth"/> × 4 bytes per row.</summary>
    public required byte[] Pixels { get; init; }

    public required int PixelWidth { get; init; }

    public required int PixelHeight { get; init; }

    /// <summary>Size in logical pixels; the pixels were rendered at <see cref="Scale"/> times this.</summary>
    public required int Width { get; init; }

    public required int Height { get; init; }

    public required double Scale { get; init; }

    /// <summary>Locked: clicks go through to the window below. Unlocked: the user can drag it.</summary>
    public required bool ClickThrough { get; init; }

    /// <summary>Overlay layer (above fullscreen windows) rather than the top layer (below them).</summary>
    public required bool OverFullscreen { get; init; }

    /// <summary>A snapshot of the saved positions, most recently used first.</summary>
    public required IReadOnlyList<ScreenPosition> Positions { get; init; }
}