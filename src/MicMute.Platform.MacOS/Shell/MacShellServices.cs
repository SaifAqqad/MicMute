using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Core.Resources;
using MicMute.Platform.MacOS.Native;
using static MicMute.Platform.MacOS.Native.ObjC;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>
/// Menu-bar item (NSStatusItem) with SF Symbols template images (tinted by macOS for light/dark/accent)
/// and a native NSMenu. Clicking opens the menu (native behavior); Option reveals alternate items
/// ("Open config file", "Show logs") instead of v1's Shift-click.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe class StatusBarTray : ITrayService
{
    private static StatusBarTray? s_instance;
    private static nint s_targetClass;
    private readonly Dictionary<long, (TrayMenuItem Item, bool Alternate)> _items = [];
    private nint _statusItem;
    private nint _target;

    public StatusBarTray()
    {
        s_instance = this;
        OnMainThread(() =>
        {
            EnsureTargetClass();
            _target = New("MicMuteMenuTarget");
            _statusItem = Send(Send(Class("NSStatusBar"), Sel("systemStatusBar")), Sel("statusItemWithLength:"), -1.0);
            Send(_statusItem, Sel("retain"));
        });
    }

    public bool IsAvailable => true;

    public event Action<string, bool>? ItemInvoked;

    /// <summary>Clicking a menu-bar item opens its menu on macOS, so there's no separate activation.</summary>
    public event Action? Activated
    {
        add { }
        remove { }
    }

    private static void EnsureTargetClass()
    {
        if (s_targetClass != 0)
            return;
        s_targetClass = objc_allocateClassPair(Class("NSObject"), "MicMuteMenuTarget", 0);
        class_addMethod(s_targetClass, Sel("menuItemClicked:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMenuItem, "v@:@");
        objc_registerClassPair(s_targetClass);
    }

    [UnmanagedCallersOnly]
    private static void OnMenuItem(nint self, nint selector, nint sender)
    {
        if (s_instance is not { } tray)
            return;
        var tag = SendInt(sender, Sel("tag"));
        if (tray._items.TryGetValue(tag, out var entry))
            ThreadPool.QueueUserWorkItem(_ => tray.ItemInvoked?.Invoke(entry.Item.Id, entry.Alternate));
    }

    public void Update(TrayState state) => OnMainThread(() =>
    {
        if (_statusItem == 0)
            return;
        var symbol = state.State switch
        {
            MicState.Muted => "mic.slash.fill",
            MicState.Online => "mic.fill",
            _ => "mic",
        };
        var image = Send(Class("NSImage"), Sel("imageWithSystemSymbolName:accessibilityDescription:"), NSString(symbol), NSString(state.Tooltip));
        Send(image, Sel("setTemplate:"), 1);
        var button = Send(_statusItem, Sel("button"));
        Send(button, Sel("setImage:"), image);
        Send(button, Sel("setToolTip:"), NSString(state.Tooltip));

        _items.Clear();
        long nextTag = 1;
        var menu = BuildMenu(state.Menu, ref nextTag);
        Send(_statusItem, Sel("setMenu:"), menu);
    });

    private nint BuildMenu(IReadOnlyList<TrayMenuItem> items, ref long nextTag)
    {
        var menu = Send(New("NSMenu"), Sel("autorelease"));
        Send(menu, Sel("setAutoenablesItems:"), 0);
        foreach (var item in items)
        {
            if (item.IsSeparator)
            {
                Send(menu, Sel("addItem:"), Send(Class("NSMenuItem"), Sel("separatorItem")));
                continue;
            }
            var menuItem = CreateItem(item, false, ref nextTag);
            if (item.Children is { Count: > 0 } children)
                Send(menuItem, Sel("setSubmenu:"), BuildMenu(children, ref nextTag));
            Send(menu, Sel("addItem:"), menuItem);

            if (item.Alternate is { } alternate)
            {
                var alt = CreateItem(alternate, true, ref nextTag);
                Send(alt, Sel("setAlternate:"), 1);
                SendLong(alt, Sel("setKeyEquivalentModifierMask:"), 1L << 19 /* NSEventModifierFlagOption */);
                Send(menu, Sel("addItem:"), alt);
            }
        }
        return menu;
    }

    private nint CreateItem(TrayMenuItem item, bool alternate, ref long nextTag)
    {
        var menuItem = Send(Send(Send(Class("NSMenuItem"), Sel("alloc")), Sel("initWithTitle:action:keyEquivalent:"),
            NSString(item.Text), item.Children is { Count: > 0 } ? 0 : Sel("menuItemClicked:"), NSString(string.Empty)), Sel("autorelease"));
        Send(menuItem, Sel("setTarget:"), _target);
        Send(menuItem, Sel("setEnabled:"), item.Enabled ? 1 : 0);
        if (item.Checked is { } isChecked)
            SendLong(menuItem, Sel("setState:"), isChecked ? 1 : 0);
        var tag = nextTag++;
        SendLong(menuItem, Sel("setTag:"), tag);
        _items[tag] = (item, alternate);
        return menuItem;
    }

    public void Dispose() => OnMainThread(() =>
    {
        if (_statusItem != 0)
            Send(Send(Class("NSStatusBar"), Sel("systemStatusBar")), Sel("removeStatusItem:"), _statusItem);
    });
}

/// <summary>Frontmost app (NSWorkspace), visible apps and fullscreen detection (CGWindowList).</summary>
[SupportedOSPlatform("macos")]
public sealed unsafe partial class MacWindowTracker : IWindowTracker
{
    private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private readonly Timer _timer;
    private int _lastPid;

    public MacWindowTracker() => _timer = new Timer(_ => Poll(), null, 500, 500);

    public bool CanTrackForeground => true;

    public event Action<AppInfo?>? ForegroundChanged;

    private void Poll()
    {
        var app = GetForegroundApp();
        if ((app?.ProcessId ?? 0) == _lastPid)
            return;
        _lastPid = app?.ProcessId ?? 0;
        ForegroundChanged?.Invoke(app);
    }

    public AppInfo? GetForegroundApp()
    {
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
        var apps = Send(Send(Class("NSWorkspace"), Sel("sharedWorkspace")), Sel("runningApplications"));
        var count = SendInt(apps, Sel("count"));
        var visiblePids = includeBackground ? null : VisibleWindowOwners();
        var result = new List<AppInfo>();
        for (long i = 0; i < count; i++)
        {
            var app = Send(apps, Sel("objectAtIndex:"), (nint)i);
            if (Describe(app) is not { } info)
                continue;
            if (visiblePids is null || visiblePids.Contains(info.ProcessId))
                result.Add(info);
        }
        return result;
    }

    /// <summary>PIDs owning an on-screen, normal-layer window (owner fields need no Screen Recording permission).</summary>
    private static HashSet<int> VisibleWindowOwners() => [.. Windows().Where(w => w.Layer == 0).Select(w => w.Pid)];

    private static List<(int Pid, int Layer, double Width, double Height)> Windows()
    {
        var result = new List<(int, int, double, double)>();
        var list = CGWindowListCopyWindowInfo(1 /* OnScreenOnly */ | 16 /* ExcludeDesktopElements */, 0);
        if (list == 0)
            return result;
        try
        {
            var pidKey = CFString("kCGWindowOwnerPID");
            var layerKey = CFString("kCGWindowLayer");
            var boundsKey = CFString("kCGWindowBounds");
            var widthKey = CFString("Width");
            var heightKey = CFString("Height");
            var count = CFArrayGetCount(list);
            for (nint i = 0; i < count; i++)
            {
                var dict = CFArrayGetValueAtIndex(list, i);
                int pid = 0, layer = 0;
                double width = 0, height = 0;
                CFNumberGetValue(CFDictionaryGetValue(dict, pidKey), 9 /* kCFNumberIntType */, &pid);
                CFNumberGetValue(CFDictionaryGetValue(dict, layerKey), 9, &layer);
                var bounds = CFDictionaryGetValue(dict, boundsKey);
                if (bounds != 0)
                {
                    CFNumberGetValue(CFDictionaryGetValue(bounds, widthKey), 13 /* kCFNumberDoubleType */, &width);
                    CFNumberGetValue(CFDictionaryGetValue(bounds, heightKey), 13, &height);
                }
                result.Add((pid, layer, width, height));
            }
            foreach (var key in new[] { pidKey, layerKey, boundsKey, widthKey, heightKey })
                CFRelease(key);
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
            return false;
        var display = CGMainDisplayID();
        var screenWidth = CGDisplayPixelsWide(display);
        var screenHeight = CGDisplayPixelsHigh(display);
        return Windows().Any(w => w.Pid == front.ProcessId && w.Layer == 0 && w.Width >= screenWidth && w.Height >= screenHeight);
    }

    public void Dispose() => _timer.Dispose();

    [LibraryImport(CG)] private static partial nint CGWindowListCopyWindowInfo(uint option, uint relativeToWindow);
    [LibraryImport(CG)] private static partial uint CGMainDisplayID();
    [LibraryImport(CG)] private static partial nuint CGDisplayPixelsWide(uint display);
    [LibraryImport(CG)] private static partial nuint CGDisplayPixelsHigh(uint display);
}

/// <summary>Dark mode from NSUserDefaults (AppleInterfaceStyle), polled for changes.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacTheme : IThemeService, IDisposable
{
    private readonly Timer _timer;

    public MacTheme()
    {
        IsDark = Read();
        _timer = new Timer(_ =>
        {
            var dark = Read();
            if (dark == IsDark)
                return;
            IsDark = dark;
            Changed?.Invoke();
        }, null, 2000, 2000);
    }

    public bool IsDark { get; private set; }

    public bool IsSystemDark => IsDark;

    public event Action? Changed;

    private static bool Read()
    {
        var defaults = Send(Class("NSUserDefaults"), Sel("standardUserDefaults"));
        return FromNSString(Send(defaults, Sel("stringForKey:"), NSString("AppleInterfaceStyle"))) == "Dark";
    }

    public void Dispose() => _timer.Dispose();
}

/// <summary>Login item through SMAppService (macOS 13+); shows in System Settings ▸ General ▸ Login Items.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacAutostart : IAutostartService
{
    private static nint Service => Send(Class("SMAppService"), Sel("mainAppService"));

    public bool IsEnabled => Service != 0 && SendInt(Service, Sel("status")) == 1; // SMAppServiceStatusEnabled

    public bool SupportsElevated => false;

    public bool IsElevated => false;

    public unsafe string? SetEnabled(bool enabled, bool elevated, string arguments)
    {
        if (Service == 0)
            return "Login items need macOS 13 or later.";
        nint error = 0;
        var ok = SendBool(Service, Sel(enabled ? "registerAndReturnError:" : "unregisterAndReturnError:"), (nint)(&error));
        return ok ? null : FromNSString(Send(error, Sel("localizedDescription"))) ?? "SMAppService failed";
    }
}

/// <summary>Feedback sounds via NSSound on a chosen output device (by CoreAudio UID).</summary>
[SupportedOSPlatform("macos")]
public sealed unsafe class MacSoundPlayer(Func<string?, string?> resolveDeviceUid) : ISoundPlayer
{
    private readonly Dictionary<string, byte[]> _cache = [];
    private nint _current;

    public void Prepare(string? device)
    {
        foreach (var kind in Enum.GetValues<SoundKind>())
            _cache[kind.ToString()] = BuiltInResources.ReadSound(kind);
    }

    public void Play(SoundKind kind, string? customFile, string? device, int volume)
    {
        var key = customFile ?? kind.ToString();
        if (!_cache.TryGetValue(key, out var bytes))
            _cache[key] = bytes = customFile is not null ? File.ReadAllBytes(customFile) : BuiltInResources.ReadSound(kind);
        var uid = resolveDeviceUid(device);
        OnMainThread(() =>
        {
            if (_current != 0)
            {
                Send(_current, Sel("stop"));
                Send(_current, Sel("release"));
            }
            fixed (byte* p = bytes)
            {
                var data = Send(Class("NSData"), Sel("dataWithBytes:length:"), (nint)p, bytes.Length);
                _current = Send(Send(Class("NSSound"), Sel("alloc")), Sel("initWithData:"), data);
            }
            if (_current == 0)
                return;
            if (uid is not null)
                Send(_current, Sel("setPlaybackDeviceIdentifier:"), NSString(uid));
            Send(_current, Sel("setVolume:"), Math.Clamp(volume, 0, 100) / 100f);
            Send(_current, Sel("play"));
        });
    }

    public void Dispose()
    {
    }
}

/// <summary>Notifications through Notification Center (osascript works without a signed bundle).</summary>
[SupportedOSPlatform("macos")]
public sealed class MacNotifications : INotificationService
{
    public void Notify(string title, string message)
    {
        try
        {
            static string Escape(string s) => s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
            Process.Start(new ProcessStartInfo("/usr/bin/osascript", ["-e", $"display notification \"{Escape(message)}\" with title \"{Escape(title)}\""]) { UseShellExecute = false })?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warn("Notify", ex.Message);
        }
    }
}
