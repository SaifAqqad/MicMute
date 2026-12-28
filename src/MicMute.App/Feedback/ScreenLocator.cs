using Avalonia.Controls;
using Avalonia.Platform;
using MicMute.Core.Config;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Shell;
using MicMute.Platform.MacOS.Shell;
using MicMute.Platform.Windows;
using System.Runtime.Versioning;

namespace MicMute.App.Feedback;

/// <summary>
/// Matches saved positions to a window's screens. Avalonia only knows a screen by its model name, which
/// displays of the same model share, or on Linux by its connector, so the IDs come from the system.
/// </summary>
internal sealed class ScreenLocator
{
    private readonly Screens _screens;
    private List<(Screen Screen, DisplayIdentity Identity)>? _known;

    public ScreenLocator(Screens screens)
    {
        _screens = screens;
        _screens.Changed += (_, _) => _known = null;
    }

    // Kept until the displays change: dragging a window saves its position on every move.
    private List<(Screen Screen, DisplayIdentity Identity)> Known => _known ??= Identify(_screens.All);

    public IReadOnlyList<DisplayIdentity> Identities => [.. Known.Select(k => k.Identity)];

    /// <summary>The screen <paramref name="saved"/> belongs to, or null if it's not connected or names none.</summary>
    /// <param name="all">Every saved position, so an old ID doesn't claim another position's screen.</param>
    public Screen? Find(ScreenPosition saved, IReadOnlyList<ScreenPosition> all)
    {
        if (saved.DisplayId is null)
        {
            return null;
        }

        var match = DisplayIdentity.Find(saved.DisplayId, all.Select(p => p.DisplayId), Identities);
        return match is null ? null : Known.Find(k => ReferenceEquals(k.Identity, match)).Screen;
    }

    public DisplayIdentity Identity(Screen screen) =>
        Known.Find(k => k.Screen.Equals(screen)).Identity ?? Named(screen);

    private static DisplayIdentity Named(Screen screen) => new(screen.DisplayName ?? string.Empty, screen.DisplayName);

    private static List<(Screen Screen, DisplayIdentity Identity)> Identify(IReadOnlyList<Screen> screens) =>
        OperatingSystem.IsWindows() ? IdentifyWindows(screens)
        : OperatingSystem.IsMacOS() ? IdentifyMac(screens)
        : OperatingSystem.IsLinux() ? IdentifyLinux(screens)
        : [.. screens.Select(s => (s, Named(s)))];

    [SupportedOSPlatform("macos")]
    private static List<(Screen Screen, DisplayIdentity Identity)> IdentifyMac(IReadOnlyList<Screen> screens) =>
        [.. screens.Select(s => (s, s.TryGetPlatformHandle() is { Handle: not 0 } display ? MacDisplays.Identify((uint)display.Handle, s.DisplayName) : Named(s)))];

    [SupportedOSPlatform("linux")]
    private static List<(Screen Screen, DisplayIdentity Identity)> IdentifyLinux(IReadOnlyList<Screen> screens) =>
        [.. screens.Select(s => (s, s.DisplayName is { Length: > 0 } connector ? LinuxDisplays.Identify(connector) : Named(s)))];

    [SupportedOSPlatform("windows")]
    private static List<(Screen Screen, DisplayIdentity Identity)> IdentifyWindows(IReadOnlyList<Screen> screens)
    {
        var displays = WindowsPlatform.Displays();
        var result = new List<(Screen Screen, DisplayIdentity Identity)>();
        foreach (var screen in screens)
        {
            var device = screen.TryGetPlatformHandle() is { } handle ? WindowsPlatform.DisplayDeviceName(handle.Handle) : null;
            var display = device is null ? null : displays.Find(d => d.DeviceName == device);
            // Avalonia's name is the one 2.0.x saved.
            result.Add((screen, display is null ? Named(screen) : display.Identity with { Name = screen.DisplayName }));
        }

        return result;
    }
}