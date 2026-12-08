using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Shell;

/// <summary>Where the app-drawn X11 overlay window can't do its job fully, and why.</summary>
public static partial class X11OverlaySupport
{
    private const string Lib = "libX11.so.6";

    /// <summary>
    /// For the settings: on Wayland the window goes through XWayland, which can't keep it above
    /// fullscreen windows or place it reliably; on X11 without a compositor it can't be see-through.
    /// Null when the window works fully.
    /// </summary>
    public static string? Limitation()
    {
        if (LinuxSession.IsWayland)
        {
            return Localizer.Current.Get(StringsKeys.overlay_limitation_xwayland);
        }

        return LinuxSession.IsX11 && HasCompositor() == false ? Localizer.Current.Get(StringsKeys.overlay_limitation_noCompositor) : null;
    }

    /// <summary>A compositing manager owns the _NET_WM_CM_Sn selection (EWMH); null if X can't be asked.</summary>
    private static bool? HasCompositor()
    {
        try
        {
            var display = XOpenDisplay(0);
            if (display == 0)
            {
                return null;
            }

            try
            {
                var selection = XInternAtom(display, $"_NET_WM_CM_S{XDefaultScreen(display)}", 0);
                return XGetSelectionOwner(display, selection) != 0;
            }
            finally
            {
                XCloseDisplay(display);
            }
        }
        catch (DllNotFoundException)
        {
            return null;
        }
    }

    [LibraryImport(Lib)] private static partial nint XOpenDisplay(nint name);
    [LibraryImport(Lib)] private static partial int XCloseDisplay(nint display);
    [LibraryImport(Lib)] private static partial int XDefaultScreen(nint display);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] private static partial nint XInternAtom(nint display, string name, int onlyIfExists);
    [LibraryImport(Lib)] private static partial nint XGetSelectionOwner(nint display, nint selection);
}