using MicMute.Core.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>
/// The UI's render timer follows the active displays and can't start while there are none (the display is
/// asleep, or MicMute was launched over SSH with the screen off), which would end MicMute right at launch.
/// </summary>
[SupportedOSPlatform("macos")]
public static unsafe partial class MacDisplays
{
    private const string CoreVideo = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    /// <summary>Blocks until the render timer can start, checking the same way it does.</summary>
    public static void WaitUntilActive()
    {
        if (CanFollowDisplays())
        {
            return;
        }

        Log.Info("Display", "No active display, waiting for one before showing anything");
        while (!CanFollowDisplays())
        {
            Thread.Sleep(PollInterval);
        }

        Log.Info("Display", "A display is active again");
    }

    private static bool CanFollowDisplays()
    {
        nint link;
        if (CVDisplayLinkCreateWithActiveCGDisplays(&link) != 0)
        {
            return false;
        }

        CVDisplayLinkRelease(link);
        return true;
    }

    [LibraryImport(CoreVideo)] private static partial int CVDisplayLinkCreateWithActiveCGDisplays(nint* link);
    [LibraryImport(CoreVideo)] private static partial void CVDisplayLinkRelease(nint link);
}