using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Input;
using MicMute.Platform.Linux.Wayland.Native;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>The layer surface: placing it on a display, and drawing frames into shared-memory buffers.</summary>
public sealed unsafe partial class WaylandOverlaySurface
{
    private const uint LayerTop = 2, LayerOverlay = 3;
    private const uint AnchorTop = 1, AnchorLeft = 4;
    private readonly List<WaylandProxy> _buffers = [];
    private WaylandOverlayFrame? _frame;
    private IReadOnlyList<ScreenPosition>? _placedFrom;
    private WaylandOutput? _output;
    private WaylandProxy? _surface, _layer, _viewport, _fractionalScale;
    private bool _configured;
    private int _left, _top, _width, _height;
    private bool _clickThrough;
    private uint _layerKind;

    private void Apply(WaylandOverlayFrame? frame)
    {
        _frame = frame;
        if (frame is null)
        {
            DestroySurface();
            _placedFrom = null;
            return;
        }

        var moved = _placedFrom is null || !SamePositions(_placedFrom, frame.Positions);
        if (_dropped is { } dropped)
        {
            if (frame.Positions.Count > 0 && SamePositions([dropped], [frame.Positions[0]]))
            {
                (_dropped, _placedFrom, moved) = (null, frame.Positions, false);
            }
            else if (Environment.TickCount64 - _droppedAt < 2000)
            {
                moved = false;
            }
            else
            {
                _dropped = null;
            }
        }

        if (!_dragging && (_surface is null || moved))
        {
            Place(frame);
        }

        if (_surface is null || _layer is null)
        {
            CreateSurface(frame);
            return;
        }

        var layer = frame.OverFullscreen ? LayerOverlay : LayerTop;
        if (layer != _layerKind)
        {
            if (_layer.Version < 2)
            {
                DestroySurface();
                CreateSurface(frame);
                return;
            }

            _layerKind = layer;
            _layer.Send(8, WlArgument.Uint(layer));
        }

        if (frame.ClickThrough != _clickThrough)
        {
            SetInputRegion(frame.ClickThrough);
        }

        if (frame.Width != _width || frame.Height != _height)
        {
            _width = frame.Width;
            _height = frame.Height;
            _layer.Send(0, WlArgument.Uint((uint)_width), WlArgument.Uint((uint)_height));
            ClampToOutput();
            SetMargins();
        }

        if (_configured)
        {
            Draw(frame);
        }
        else
        {
            _surface.Send(6); // commit; the frame is drawn once the compositor configures the surface
        }
    }

    /// <summary>Picks the display and margins from the saved positions, as the X11 overlay does.</summary>
    private void Place(WaylandOverlayFrame frame)
    {
        _placedFrom = frame.Positions;
        WaylandOutput? output = null;
        int left = 0, top = 0;
        var displays = _outputs.Where(o => o.Width > 0).Select(o => o.Identity).OfType<DisplayIdentity>().ToList();
        foreach (var saved in frame.Positions)
        {
            var match = saved.DisplayId is { } id ? DisplayIdentity.Find(id, frame.Positions.Select(p => p.DisplayId), displays) : null;
            output = match is null ? null : _outputs.Find(o => ReferenceEquals(o.Identity, match));
            if (output is null && saved.DisplayId is not null)
            {
                continue;
            }

            output ??= PrimaryOutput;
            if (output is not null)
            {
                left = (int)Math.Round(saved.X * output.Width);
                top = (int)Math.Round(saved.Y * output.Height);
                break;
            }
        }

        if (output is null)
        {
            // v1's default: the top-right corner of the primary display (96%, 5%).
            output = PrimaryOutput;
            left = output is null ? 32 : (int)(0.96 * output.Width) - frame.Width;
            top = output is null ? 32 : (int)(0.05 * output.Height);
        }

        if (output != _output)
        {
            DestroySurface();
            _output = output;
            if (output is not null)
            {
                SetScale(output.Scale); // a first guess; the surface's preferred scale refines it
            }
        }

        _width = frame.Width;
        _height = frame.Height;
        (_left, _top) = (left, top);
        ClampToOutput();
        if (_layer is not null)
        {
            SetMargins();
        }
    }

    private void CreateSurface(WaylandOverlayFrame frame)
    {
        if (_compositor is null || _layerShell is null)
        {
            return;
        }

        _surface = new WaylandProxy(_compositor.Create(0, WaylandProtocols.Surface, WlArgument.NewId), OnSurfaceEvent);
        // A fractional scale needs the viewporter to map the buffer back to the surface's size.
        if (_fractionalScales is not null && _viewporter is not null)
        {
            _fractionalScale = new WaylandProxy(_fractionalScales.Create(1, WaylandProtocols.FractionalScale, WlArgument.NewId, WlArgument.Object(_surface.Handle)),
                (_, args) => SetScale(args[0].U / 120.0));
        }

        if (_viewporter is not null)
        {
            _viewport = new WaylandProxy(_viewporter.Create(1, WaylandProtocols.Viewport, WlArgument.NewId, WlArgument.Object(_surface.Handle)));
        }

        _layerKind = frame.OverFullscreen ? LayerOverlay : LayerTop;
        var space = Marshal.StringToCoTaskMemUTF8("micmute-overlay");
        try
        {
            _layer = new WaylandProxy(_layerShell.Create(0, WaylandProtocols.LayerSurface, WlArgument.NewId, WlArgument.Object(_surface.Handle),
                WlArgument.Object(_output?.Proxy?.Handle ?? 0), WlArgument.Uint(_layerKind), WlArgument.Object(space)), OnLayerEvent);
        }
        finally
        {
            Marshal.FreeCoTaskMem(space);
        }

        _width = frame.Width;
        _height = frame.Height;
        _configured = false;
        _layer.Send(0, WlArgument.Uint((uint)_width), WlArgument.Uint((uint)_height));
        _layer.Send(1, WlArgument.Uint(AnchorTop | AnchorLeft));
        _layer.Send(2, WlArgument.Int(-1)); // ignore panels' exclusive zones: margins count from the display's edge
        SetMargins();
        _layer.Send(4, WlArgument.Uint(0)); // never takes keyboard focus
        SetInputRegion(frame.ClickThrough);
        _surface.Send(6);
    }

    private void OnLayerEvent(uint opcode, WlArgument* args)
    {
        if (opcode == 0)
        {
            _layer?.Send(6, WlArgument.Uint(args[0].U)); // ack_configure
            _configured = true;
            if (_frame is { } frame)
            {
                Draw(frame);
            }
        }
        else
        {
            // closed: the display went away or the compositor dropped the surface. A display change places it again.
            DestroySurface();
        }
    }

    private void OnSurfaceEvent(uint opcode, WlArgument* args)
    {
        if (_fractionalScale is not null)
        {
            return;
        }

        if (opcode == 0 && _outputs.Find(o => o.Proxy?.Handle == args[0].O) is { } output && _surface?.Version < 6)
        {
            SetScale(output.Scale); // enter
        }
        else if (opcode == 2)
        {
            SetScale(args[0].I); // preferred_buffer_scale
        }
    }

    private void SetMargins() =>
        _layer?.Send(3, WlArgument.Int(_top), WlArgument.Int(0), WlArgument.Int(0), WlArgument.Int(_left));

    private void ClampToOutput()
    {
        if (_output is { Width: > 0 } output)
        {
            _left = Math.Clamp(_left, 0, Math.Max(0, output.Width - _width));
            _top = Math.Clamp(_top, 0, Math.Max(0, output.Height - _height));
        }
    }

    private void SetInputRegion(bool clickThrough)
    {
        if (_surface is null || _compositor is null)
        {
            return;
        }

        _clickThrough = clickThrough;
        if (clickThrough)
        {
            // An empty region: the pointer passes through to whatever is below.
            var region = new WaylandProxy(_compositor.Create(1, WaylandProtocols.Region, WlArgument.NewId));
            _surface.Send(5, WlArgument.Object(region.Handle));
            region.Destroy(0);
        }
        else
        {
            _surface.Send(5, WlArgument.Object(0));
        }
    }

    private void Draw(WaylandOverlayFrame frame)
    {
        if (_surface is null || _shm is null || CreateBuffer(frame) is not { } buffer)
        {
            return;
        }

        _surface.Send(1, WlArgument.Object(buffer.Handle), WlArgument.Int(0), WlArgument.Int(0));
        if (_viewport is not null)
        {
            _viewport.Send(2, WlArgument.Int(frame.Width), WlArgument.Int(frame.Height));
        }
        else if (_surface.Version >= 3)
        {
            _surface.Send(8, WlArgument.Int(Math.Max(1, (int)Math.Round(frame.Scale))));
        }

        if (_surface.Version >= 4)
        {
            _surface.Send(9, WlArgument.Int(0), WlArgument.Int(0), WlArgument.Int(frame.PixelWidth), WlArgument.Int(frame.PixelHeight));
        }
        else
        {
            _surface.Send(2, WlArgument.Int(0), WlArgument.Int(0), WlArgument.Int(frame.Width), WlArgument.Int(frame.Height));
        }

        _surface.Send(6);
    }

    /// <summary>
    /// One buffer per frame: the overlay only redraws when its state changes, so there is nothing to
    /// gain from reusing them. The compositor keeps its own mapping, so ours is dropped right away.
    /// </summary>
    private WaylandProxy? CreateBuffer(WaylandOverlayFrame frame)
    {
        var stride = frame.PixelWidth * 4;
        var size = stride * frame.PixelHeight;
        if (size <= 0 || frame.Pixels.Length < size)
        {
            return null;
        }

        var fd = WaylandNative.memfd_create("micmute-overlay", WaylandNative.MfdCloexec);
        if (fd < 0)
        {
            Log.Warn(Source, $"memfd_create failed: {Marshal.GetLastPInvokeError()}");
            return null;
        }

        try
        {
            if (WaylandNative.ftruncate(fd, size) < 0)
            {
                return null;
            }

            var memory = WaylandNative.mmap(0, (nuint)size, WaylandNative.ProtRead | WaylandNative.ProtWrite, WaylandNative.MapShared, fd, 0);
            if (memory == -1)
            {
                return null;
            }

            Marshal.Copy(frame.Pixels, 0, memory, size);
            WaylandNative.munmap(memory, (nuint)size);

            var pool = new WaylandProxy(_shm!.Create(0, WaylandProtocols.ShmPool, WlArgument.NewId, new WlArgument { H = fd }, WlArgument.Int(size)));
            WaylandProxy? buffer = null;
            buffer = new WaylandProxy(pool.Create(0, WaylandProtocols.Buffer, WlArgument.NewId, WlArgument.Int(0), WlArgument.Int(frame.PixelWidth),
                WlArgument.Int(frame.PixelHeight), WlArgument.Int(stride), WlArgument.Uint(0)), (_, _) => ReleaseBuffer(buffer!));
            pool.Destroy(1);
            _buffers.Add(buffer);
            return buffer;
        }
        finally
        {
            LibC.close(fd); // libwayland sent its own copy
        }
    }

    private void ReleaseBuffer(WaylandProxy buffer)
    {
        _buffers.Remove(buffer);
        buffer.Destroy(0);
    }

    private void DestroySurface()
    {
        _dragging = false;
        _layer?.Destroy(7);
        _viewport?.Destroy(0);
        _fractionalScale?.Destroy(0);
        _surface?.Destroy(0);
        _layer = _viewport = _fractionalScale = _surface = null;
        _configured = false;
        _pointerInside = false;
        foreach (var buffer in _buffers)
        {
            buffer.Destroy(0);
        }

        _buffers.Clear();
    }

    private static bool SamePositions(IReadOnlyList<ScreenPosition> a, IReadOnlyList<ScreenPosition> b) =>
        ReferenceEquals(a, b) || (a.Count == b.Count && a.Zip(b).All(p => p.First.DisplayId == p.Second.DisplayId
            && Math.Abs(p.First.X - p.Second.X) < 1e-6 && Math.Abs(p.First.Y - p.Second.Y) < 1e-6));
}