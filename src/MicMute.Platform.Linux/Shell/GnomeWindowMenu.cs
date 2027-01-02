using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Shell;

/// <summary>Asks Mutter to open its window menu for an X11 or XWayland window.</summary>
public static partial class GnomeWindowMenu
{
    private const string Lib = "libX11.so.6";

    /// <summary>Send the GTK client message with the pointer position in root pixels.</summary>
    public static unsafe bool Show(nint window, int x, int y)
    {
        var display = XOpenDisplay(0);
        if (display == 0)
        {
            return false;
        }

        try
        {
            // XEvent occupies 24 native longs. The first fields follow XClientMessageEvent.
            var message = stackalloc nint[24];
            new Span<nint>(message, 24).Clear();
            *(int*)message = 33; // ClientMessage
            message[3] = display;
            message[4] = window;
            message[5] = XInternAtom(display, "_GTK_SHOW_WINDOW_MENU", 0);
            *(int*)(message + 6) = 32;
            // data.l[0] is the default device (0).
            message[8] = x;
            message[9] = y;
            const int SubstructureNotifyMask = 1 << 19, SubstructureRedirectMask = 1 << 20;
            return XSendEvent(display, XDefaultRootWindow(display), 0, SubstructureNotifyMask | SubstructureRedirectMask, message) != 0;
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    [LibraryImport(Lib)] private static partial nint XOpenDisplay(nint name);
    [LibraryImport(Lib)] private static partial int XCloseDisplay(nint display);
    [LibraryImport(Lib)] private static partial nint XDefaultRootWindow(nint display);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] private static partial nint XInternAtom(nint display, string name, int onlyIfExists);
    [LibraryImport(Lib)] private static unsafe partial int XSendEvent(nint display, nint window, int propagate, nint mask, nint* message);
}
