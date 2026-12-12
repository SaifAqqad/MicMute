using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.MacOS.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.MacOS.Native.ObjC;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>Frontmost app (NSWorkspace), visible apps and fullscreen detection (CGWindowList).</summary>
[SupportedOSPlatform("macos")]
public sealed unsafe partial class MacWindowTracker : IWindowTracker
{
    private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const int MenuBarLayer = 24; // kCGMainMenuWindowLevel
    private const double MaxNotchHeight = 50;
    private readonly Timer _timer;
    private int _lastPid;

    public MacWindowTracker() => _timer = new Timer(_ => Poll(), null, 500, 500);

    public bool CanTrackForeground => true;

    public event Action<AppInfo?>? ForegroundChanged;

    private void Poll()
    {
        var app = GetForegroundApp();
        if ((app?.ProcessId ?? 0) == _lastPid)
        {
            return;
        }

        _lastPid = app?.ProcessId ?? 0;
        ForegroundChanged?.Invoke(app);
    }

    public AppInfo? GetForegroundApp()
    {
        using var pool = new AutoreleasePool();
        var running = Send(Send(Class("NSWorkspace"), Sel("sharedWorkspace")), Sel("frontmostApplication"));
        return running == 0 ? null : Describe(running);
    }

    private static AppInfo? Describe(nint runningApplication)
    {
        var pid = (int)SendInt(runningApplication, Sel("processIdentifier"));
        var bundleId = FromNSString(Send(runningApplication, Sel("bundleIdentifier")));
        var url = Send(runningApplication, Sel("executableURL"));
        var path = url == 0 ? null : FromNSString(Send(url, Sel("path")));
        var name = FromNSString(Send(runningApplication, Sel("localizedName")));
        var executable = path is null ? name : Path.GetFileName(path);
        return executable is null ? null : new AppInfo(executable, pid) { AppId = bundleId, Path = path, Description = name };
    }

    public IReadOnlyList<AppInfo> GetRunningApps(bool includeBackground)
    {
        using var pool = new AutoreleasePool();
        var apps = Send(Send(Class("NSWorkspace"), Sel("sharedWorkspace")), Sel("runningApplications"));
        var count = SendInt(apps, Sel("count"));
        var visiblePids = includeBackground ? null : VisibleWindowOwners();
        var result = new List<AppInfo>();
        for (long i = 0; i < count; i++)
        {
            var app = Send(apps, Sel("objectAtIndex:"), (nint)i);
            if (Describe(app) is not { } info)
            {
                continue;
            }

            if (visiblePids is null || visiblePids.Contains(info.ProcessId))
            {
                result.Add(info);
            }
        }
        return result;
    }

    /// <summary>PIDs owning an on-screen, normal-layer window (owner fields need no Screen Recording permission).</summary>
    private static HashSet<int> VisibleWindowOwners() => [.. Windows().Where(w => w.Layer == 0).Select(w => w.Pid)];

    private static List<(int Pid, int Layer, CGRect Bounds)> Windows()
    {
        var result = new List<(int, int, CGRect)>();
        var list = CGWindowListCopyWindowInfo(1 /* OnScreenOnly */ | 16 /* ExcludeDesktopElements */, 0);
        if (list == 0)
        {
            return result;
        }

        try
        {
            var pidKey = CFString("kCGWindowOwnerPID");
            var layerKey = CFString("kCGWindowLayer");
            var boundsKey = CFString("kCGWindowBounds");
            var count = CFArrayGetCount(list);
            for (nint i = 0; i < count; i++)
            {
                var dict = CFArrayGetValueAtIndex(list, i);
                int pid = 0, layer = 0;
                var rect = default(CGRect);
                CFNumberGetValue(CFDictionaryGetValue(dict, pidKey), 9 /* kCFNumberIntType */, &pid);
                CFNumberGetValue(CFDictionaryGetValue(dict, layerKey), 9, &layer);
                var bounds = CFDictionaryGetValue(dict, boundsKey);
                if (bounds != 0)
                {
                    CGRectMakeWithDictionaryRepresentation(bounds, &rect);
                }
                result.Add((pid, layer, rect));
            }
            foreach (var key in new[] { pidKey, layerKey, boundsKey })
            {
                CFRelease(key);
            }
        }
        finally
        {
            CFRelease(list);
        }
        return result;
    }

    public bool IsForegroundFullscreen()
    {
        var front = GetForegroundApp();
        if (front is null)
        {
            return false;
        }

        var windows = Windows();
        var fronts = windows.Where(w => w.Pid == front.ProcessId && w.Layer == 0).Select(w => w.Bounds).ToList();
        return Displays().Any(display =>
        {
            // Fullscreen apps start below the notch, as high as the menu bar. A maximized window does
            // too, but the menu bar is only on screen with that one.
            var hasMenuBar = windows.Any(w => w.Layer == MenuBarLayer && w.Bounds.Width >= display.Width && display.Contains(w.Bounds));
            var top = display.Y + (hasMenuBar ? 0 : MaxNotchHeight);
            return fronts.Any(w => w.X <= display.X && w.Y <= top
                && w.X + w.Width >= display.X + display.Width && w.Y + w.Height >= display.Y + display.Height);
        });
    }

    private static List<CGRect> Displays()
    {
        const int Max = 16;
        var ids = stackalloc uint[Max];
        uint count = 0;
        return CGGetActiveDisplayList(Max, ids, &count) == 0 ? BoundsOf(new ReadOnlySpan<uint>(ids, (int)count)) : [];
    }

    private static List<CGRect> BoundsOf(ReadOnlySpan<uint> displays)
    {
        var result = new List<CGRect>();
        foreach (var display in displays)
        {
            result.Add(CGDisplayBounds(display));
        }

        return result;
    }

    public void Dispose() => _timer.Dispose();

    [LibraryImport(CG)] private static partial nint CGWindowListCopyWindowInfo(uint option, uint relativeToWindow);
    [LibraryImport(CG)] private static partial int CGGetActiveDisplayList(uint max, uint* displays, uint* count);
    [LibraryImport(CG)] private static partial CGRect CGDisplayBounds(uint display);
    [LibraryImport(CG)] private static partial byte CGRectMakeWithDictionaryRepresentation(nint dictionary, CGRect* rect);
}