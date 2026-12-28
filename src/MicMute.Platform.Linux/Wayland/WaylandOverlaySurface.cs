using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Input;
using MicMute.Platform.Linux.Input.Native;
using MicMute.Platform.Linux.Wayland.Native;
using System.Collections.Concurrent;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>
/// The overlay as a <c>zwlr_layer_shell_v1</c> surface, on its own Wayland connection: the one always-on-top,
/// click-through surface Wayland compositors (KDE Plasma, niri, Hyprland, Sway, COSMIC and other wlroots
/// ones) let an app place by itself. The app's windows run through XWayland, which can't do that. All
/// Wayland work happens on one thread; the public members can be called from any thread.
/// </summary>
public sealed unsafe partial class WaylandOverlaySurface : IDisposable
{
    private const string Source = "Wayland";
    private readonly nint _display;
    private readonly WaylandProxy _displayProxy;
    private readonly ConcurrentQueue<Action> _queue = new();
    private Thread? _thread;
    private int _wakeFd = -1;
    private volatile bool _stopping;
    private double _scale = 1;

    private WaylandOverlaySurface(nint display)
    {
        _display = display;
        // wl_display is a proxy too, but libwayland handles its events itself: no handler.
        _displayProxy = new WaylandProxy(display);
        _registry = new WaylandProxy(_displayProxy.Create(1, WaylandProtocols.Registry, WlArgument.NewId), OnRegistryEvent);
    }

    /// <summary>The scale the next frame should be rendered at (fractional where the compositor supports it).</summary>
    public double Scale => Volatile.Read(ref _scale);

    /// <summary>The overlay moved to a display with another scale: render it again at <see cref="Scale"/>.</summary>
    public event Action? ScaleChanged;

    /// <summary>The user finished dragging the overlay; raised on the Wayland thread.</summary>
    public event Action<ScreenPosition, DisplayIdentity?>? Moved;

    /// <summary>
    /// Connects to the compositor if it offers the layer shell; null otherwise (GNOME, X11 sessions,
    /// compositors without it), and then the caller falls back to an X11 window.
    /// </summary>
    public static WaylandOverlaySurface? TryCreate()
    {
        nint display;
        try
        {
            display = WaylandNative.wl_display_connect(0);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            Log.Info(Source, $"libwayland-client isn't usable: {ex.Message}");
            return null;
        }

        if (display == 0)
        {
            return null;
        }

        var surface = new WaylandOverlaySurface(display);
        // The first round trip lists the globals, the second brings the outputs' details.
        if (WaylandNative.wl_display_roundtrip(display) < 0 || WaylandNative.wl_display_roundtrip(display) < 0
            || surface._layerShell is null || surface._compositor is null || surface._shm is null)
        {
            Log.Info(Source, "The compositor doesn't offer the layer shell; the overlay uses an X11 window.");
            WaylandNative.wl_display_disconnect(display);
            return null;
        }

        surface.Start();
        Log.Info(Source, $"Overlay uses the layer shell (v{surface._layerShell.Version}); outputs: {string.Join(", ", surface._outputs.Select(o => $"{o.Name ?? "?"} {o.Width}x{o.Height}@{o.Scale}"))}");
        return surface;
    }

    /// <summary>Shows the frame, or hides the overlay for null.</summary>
    public void Update(WaylandOverlayFrame? frame) => Post(() => Apply(frame));

    private void Start()
    {
        _wakeFd = WaylandNative.eventfd(0, WaylandNative.EfdCloexec | WaylandNative.EfdNonblock);
        _thread = new Thread(Run) { IsBackground = true, Name = "Wayland overlay" };
        _thread.Start();
    }

    private void Post(Action action)
    {
        if (_stopping)
        {
            return;
        }

        _queue.Enqueue(action);
        Wake();
    }

    private void Wake()
    {
        ulong one = 1;
        LibC.write(_wakeFd, &one, sizeof(ulong));
    }

    private void Run()
    {
        var fds = stackalloc PollFd[2];
        fds[0] = new PollFd { fd = WaylandNative.wl_display_get_fd(_display), events = LibC.POLLIN };
        fds[1] = new PollFd { fd = _wakeFd, events = LibC.POLLIN };
        try
        {
            while (!_stopping)
            {
                while (_queue.TryDequeue(out var action))
                {
                    action();
                }

                while (WaylandNative.wl_display_prepare_read(_display) != 0)
                {
                    if (WaylandNative.wl_display_dispatch_pending(_display) < 0)
                    {
                        throw new IOException($"dispatch failed (error {WaylandNative.wl_display_get_error(_display)})");
                    }
                }

                WaylandNative.wl_display_flush(_display);
                fds[0].revents = fds[1].revents = 0;
                if (LibC.poll(fds, 2, -1) < 0)
                {
                    WaylandNative.wl_display_cancel_read(_display);
                    continue; // EINTR
                }

                if ((fds[0].revents & LibC.POLLIN) != 0)
                {
                    WaylandNative.wl_display_read_events(_display);
                }
                else
                {
                    WaylandNative.wl_display_cancel_read(_display);
                }

                if ((fds[0].revents & ~LibC.POLLIN) != 0)
                {
                    throw new IOException("the compositor closed the connection");
                }

                if (WaylandNative.wl_display_dispatch_pending(_display) < 0)
                {
                    throw new IOException($"dispatch failed (error {WaylandNative.wl_display_get_error(_display)})");
                }

                if ((fds[1].revents & LibC.POLLIN) != 0)
                {
                    ulong count;
                    LibC.read(_wakeFd, &count, sizeof(ulong));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Overlay connection stopped: {ex.Message}");
        }
        finally
        {
            _stopping = true;
            DestroySurface();
            WaylandNative.wl_display_disconnect(_display);
            LibC.close(_wakeFd);
        }
    }

    private void SetScale(double scale)
    {
        if (scale <= 0 || Math.Abs(scale - Scale) < 0.001)
        {
            return;
        }

        Volatile.Write(ref _scale, scale);
        ScaleChanged?.Invoke();
    }

    public void Dispose()
    {
        if (_stopping)
        {
            return;
        }

        _stopping = true;
        Wake();
        _thread?.Join(TimeSpan.FromSeconds(2));
    }
}