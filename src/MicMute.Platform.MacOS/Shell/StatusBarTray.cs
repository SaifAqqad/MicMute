using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.MacOS.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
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
    private static StatusBarTray? Current;
    private static nint TargetClass;
    private readonly Dictionary<long, (TrayMenuItem Item, bool Alternate)> _items = [];
    private nint _statusItem;
    private nint _target;

    public StatusBarTray()
    {
        Current = this;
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
        if (TargetClass != 0)
        {
            return;
        }

        TargetClass = objc_allocateClassPair(Class("NSObject"), "MicMuteMenuTarget", 0);
        class_addMethod(TargetClass, Sel("menuItemClicked:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMenuItem, "v@:@");
        objc_registerClassPair(TargetClass);
    }

    [UnmanagedCallersOnly]
    private static void OnMenuItem(nint self, nint selector, nint sender)
    {
        if (Current is not { } tray)
        {
            return;
        }

        var tag = SendInt(sender, Sel("tag"));
        if (tray._items.TryGetValue(tag, out var entry))
        {
            ThreadPool.QueueUserWorkItem(_ => tray.ItemInvoked?.Invoke(entry.Item.Id, entry.Alternate));
        }
    }

    public void Update(TrayState state) => OnMainThread(() =>
    {
        if (_statusItem == 0)
        {
            return;
        }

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
            {
                Send(menuItem, Sel("setSubmenu:"), BuildMenu(children, ref nextTag));
            }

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
        {
            SendLong(menuItem, Sel("setState:"), isChecked ? 1 : 0);
        }

        var tag = nextTag++;
        SendLong(menuItem, Sel("setTag:"), tag);
        _items[tag] = (item, alternate);
        return menuItem;
    }

    public void Dispose() => OnMainThread(() =>
    {
        if (_statusItem != 0)
        {
            Send(Send(Class("NSStatusBar"), Sel("systemStatusBar")), Sel("removeStatusItem:"), _statusItem);
        }
    });
}