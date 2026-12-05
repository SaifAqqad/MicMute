using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.DBus;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>Minimal Xlib access for EWMH window properties.</summary>
internal sealed unsafe partial class X11Windows : IDisposable
{
    private const string Lib = "libX11.so.6";
    private readonly nint _display;
    private readonly nint _root;
    private readonly nint _activeAtom, _clientListAtom, _pidAtom, _stateAtom, _hiddenAtom, _fullscreenAtom, _classAtom;

    private X11Windows(nint display)
    {
        _display = display;
        _root = XDefaultRootWindow(display);
        _activeAtom = XInternAtom(display, "_NET_ACTIVE_WINDOW", 0);
        _clientListAtom = XInternAtom(display, "_NET_CLIENT_LIST", 0);
        _pidAtom = XInternAtom(display, "_NET_WM_PID", 0);
        _stateAtom = XInternAtom(display, "_NET_WM_STATE", 0);
        _hiddenAtom = XInternAtom(display, "_NET_WM_STATE_HIDDEN", 0);
        _fullscreenAtom = XInternAtom(display, "_NET_WM_STATE_FULLSCREEN", 0);
        _classAtom = XInternAtom(display, "WM_CLASS", 0);
    }

    public static X11Windows? TryOpen()
    {
        try
        {
            var display = XOpenDisplay(0);
            return display == 0 ? null : new X11Windows(display);
        }
        catch (DllNotFoundException)
        {
            return null;
        }
    }

    public nint GetActiveWindow() => GetLongs(_root, _activeAtom) is [var w, ..] ? (nint)w : 0;

    public long[] GetClientList() => GetLongs(_root, _clientListAtom);

    public AppInfo? Describe(nint window, out bool fullscreen, out bool hidden)
    {
        var states = GetLongs(window, _stateAtom);
        fullscreen = states.Contains(_fullscreenAtom);
        hidden = states.Contains(_hiddenAtom);
        var pid = GetLongs(window, _pidAtom) is [var p, ..] ? (int)p : 0;
        var wmClass = GetClass(window);
        var name = pid > 0 ? LinuxWindowTracker.ProcessName(pid) : wmClass;
        return name is null ? null : new AppInfo(name, pid) { AppId = wmClass, Path = pid > 0 ? LinuxWindowTracker.ExePath(pid) : null };
    }

    private long[] GetLongs(nint window, nint atom)
    {
        if (XGetWindowProperty(_display, window, atom, 0, 4096, 0, 0, out _, out var format, out var count, out _, out var data) != 0 || data == 0)
        {
            return [];
        }

        try
        {
            if (format != 32 || count == 0)
            {
                return [];
            }

            var result = new long[(int)count];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = ((long*)data)[i]; // format-32 data is an array of C longs
            }

            return result;
        }
        finally
        {
            XFree(data);
        }
    }

    private string? GetClass(nint window)
    {
        if (XGetWindowProperty(_display, window, _classAtom, 0, 256, 0, 0, out _, out var format, out var count, out _, out var data) != 0 || data == 0)
        {
            return null;
        }

        try
        {
            if (format != 8 || count == 0)
            {
                return null;
            }

            var parts = Encoding.UTF8.GetString((byte*)data, (int)count).Split('\0', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 1 ? parts[1] : parts.FirstOrDefault();
        }
        finally
        {
            XFree(data);
        }
    }

    public void Dispose() => XCloseDisplay(_display);

    [LibraryImport(Lib)] private static partial nint XOpenDisplay(nint name);
    [LibraryImport(Lib)] private static partial int XCloseDisplay(nint display);
    [LibraryImport(Lib)] private static partial nint XDefaultRootWindow(nint display);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] private static partial nint XInternAtom(nint display, string name, int onlyIfExists);
    [LibraryImport(Lib)] private static partial int XFree(nint data);

    [LibraryImport(Lib)]
    private static partial int XGetWindowProperty(nint display, nint window, nint property, nint offset, nint length, int delete, nint reqType,
        out nint actualType, out int actualFormat, out nuint itemCount, out nuint bytesAfter, out nint data);
}