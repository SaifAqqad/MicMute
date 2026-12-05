using Avalonia.Controls;
using MicMute.App.Feedback.Native;
using MicMute.Core.Diagnostics;
using System.Runtime.InteropServices;

namespace MicMute.App.Feedback;

/// <summary>Native tweaks for OSD/overlay windows: no activation, no taskbar entry, click-through, above fullscreen apps.</summary>
internal static partial class WindowTweaks
{
    public static void MakeFloating(Window window, bool clickThrough)
    {
        try
        {
            var handle = window.TryGetPlatformHandle();
            if (handle is null)
            {
                return;
            }

            if (OperatingSystem.IsWindows())
            {
                const int GWL_EXSTYLE = -20;
                const long WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;
                var style = (long)GetWindowLongPtrW(handle.Handle, GWL_EXSTYLE);
                style |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_LAYERED;
                style = clickThrough ? style | WS_EX_TRANSPARENT : style & ~WS_EX_TRANSPARENT;
                SetWindowLongPtrW(handle.Handle, GWL_EXSTYLE, (nint)style);
            }
            else if (OperatingSystem.IsMacOS() && handle.HandleDescriptor == "NSWindow")
            {
                var nsWindow = handle.Handle;
                objc_msgSend_bool(nsWindow, sel_registerName("setIgnoresMouseEvents:"), clickThrough);
                objc_msgSend_long(nsWindow, sel_registerName("setLevel:"), 25); // NSStatusWindowLevel: above fullscreen apps
                // canJoinAllSpaces | stationary | fullScreenAuxiliary | ignoresCycle
                objc_msgSend_long(nsWindow, sel_registerName("setCollectionBehavior:"), 1 | 16 | 256 | 64);
                objc_msgSend_bool(nsWindow, sel_registerName("setHidesOnDeactivate:"), false);
            }
            else if (OperatingSystem.IsLinux() && handle.HandleDescriptor == "XID")
            {
                X11ClickThrough(handle.Handle, clickThrough);
            }
        }
        catch (Exception ex)
        {
            Log.Debug("Window", $"Window tweak failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Windows: moves the window to the top of the always-on-top windows. Windows orders those by
    /// activation, so a game that is topmost itself covers the overlay each time it comes to the front.
    /// </summary>
    public static void RaiseTopmost(Window window)
    {
        if (!OperatingSystem.IsWindows() || window.TryGetPlatformHandle() is not { } handle)
        {
            return;
        }

        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
        if (!SetWindowPos(handle.Handle, HwndTopmost, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_NOOWNERZORDER))
        {
            Log.Debug("Window", $"SetWindowPos failed: {Marshal.GetLastPInvokeError()}");
        }
    }

    /// <summary>
    /// X11: makes the window override-redirect, so the window manager never manages or focuses it
    /// (like a tooltip). Showing it can then never take focus from the app the user is in, which
    /// ShowActivated alone doesn't guarantee under Mutter or KWin. Unmanaged windows can't be dragged
    /// by the window manager, so call this with false before letting the user move the window.
    /// Only takes effect while the window is hidden.
    /// </summary>
    public static void SetUnmanaged(Window window, bool unmanaged)
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        try
        {
            if (window.TryGetPlatformHandle() is not { HandleDescriptor: "XID" } handle)
            {
                return;
            }

            var display = XOpenDisplay(0);
            if (display == 0)
            {
                return;
            }

            try
            {
                const ulong CWOverrideRedirect = 1 << 9;
                var attributes = new XSetWindowAttributes { override_redirect = unmanaged ? 1 : 0 };
                XChangeWindowAttributes(display, handle.Handle, CWOverrideRedirect, ref attributes);
                XFlush(display);
            }
            finally
            {
                XCloseDisplay(display);
            }
        }
        catch (Exception ex)
        {
            Log.Debug("Window", $"Override-redirect tweak failed: {ex.Message}");
        }
    }

    private static void X11ClickThrough(nint window, bool clickThrough)
    {
        var display = XOpenDisplay(0);
        if (display == 0)
        {
            return;
        }

        try
        {
            const int ShapeInput = 2, ShapeSet = 0;
            if (clickThrough)
            {
                XShapeCombineRectangles(display, window, ShapeInput, 0, 0, 0, 0, ShapeSet, 0);
            }
            else
            {
                var rect = new XRectangle { width = 4096, height = 4096 };
                XShapeCombineRectangles(display, window, ShapeInput, 0, 0, ref rect, 1, ShapeSet, 0);
            }
            XFlush(display);
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    [LibraryImport("user32.dll")] private static partial nint GetWindowLongPtrW(nint hwnd, int index);
    [LibraryImport("user32.dll")] private static partial nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int width, int height, uint flags);

    private static readonly nint HwndTopmost = -1;
    [LibraryImport("/usr/lib/libobjc.A.dylib", StringMarshalling = StringMarshalling.Utf8)] private static partial nint sel_registerName(string name);
    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")] private static partial void objc_msgSend_bool(nint receiver, nint selector, [MarshalAs(UnmanagedType.U1)] bool value);
    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")] private static partial void objc_msgSend_long(nint receiver, nint selector, long value);
    [LibraryImport("libX11.so.6")] private static partial nint XOpenDisplay(nint name);
    [LibraryImport("libX11.so.6")] private static partial int XCloseDisplay(nint display);
    [LibraryImport("libX11.so.6")] private static partial int XFlush(nint display);
    [LibraryImport("libX11.so.6")] private static partial int XChangeWindowAttributes(nint display, nint window, ulong valueMask, ref XSetWindowAttributes attributes);
    [LibraryImport("libXext.so.6")] private static partial void XShapeCombineRectangles(nint display, nint window, int kind, int x, int y, nint rects, int count, int op, int ordering);
    [LibraryImport("libXext.so.6", EntryPoint = "XShapeCombineRectangles")] private static partial void XShapeCombineRectangles(nint display, nint window, int kind, int x, int y, ref XRectangle rects, int count, int op, int ordering);
}