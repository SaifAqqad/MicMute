using MicMute.Platform.Linux.Wayland.Native;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>Globals: binding the compositor's interfaces and keeping the list of outputs.</summary>
public sealed unsafe partial class WaylandOverlaySurface
{
    private readonly WaylandProxy _registry;
    private readonly List<WaylandOutput> _outputs = [];
    private WaylandProxy? _compositor, _shm, _layerShell, _xdgOutputs, _viewporter, _fractionalScales, _cursorShapes, _relativePointers, _seat;

    private void OnRegistryEvent(uint opcode, WlArgument* args)
    {
        if (opcode == 1)
        {
            RemoveOutput(args[0].U);
            return;
        }

        var name = args[0].U;
        var version = args[2].U;
        switch (Marshal.PtrToStringUTF8(args[1].S))
        {
            case "wl_compositor":
                _compositor ??= Bind(name, WaylandProtocols.Compositor, Math.Min(version, 6));
                break;
            case "wl_shm":
                _shm ??= Bind(name, WaylandProtocols.Shm, 1);
                break;
            case "zwlr_layer_shell_v1":
                _layerShell ??= Bind(name, WaylandProtocols.LayerShell, Math.Min(version, 4));
                break;
            case "zxdg_output_manager_v1":
                _xdgOutputs ??= Bind(name, WaylandProtocols.XdgOutputManager, Math.Min(version, 3));
                _outputs.ForEach(AddXdgOutput);
                break;
            case "wp_viewporter":
                _viewporter ??= Bind(name, WaylandProtocols.Viewporter, 1);
                break;
            case "wp_fractional_scale_manager_v1":
                _fractionalScales ??= Bind(name, WaylandProtocols.FractionalScaleManager, 1);
                break;
            case "wp_cursor_shape_manager_v1":
                _cursorShapes ??= Bind(name, WaylandProtocols.CursorShapeManager, 1);
                break;
            case "zwp_relative_pointer_manager_v1":
                _relativePointers ??= Bind(name, WaylandProtocols.RelativePointerManager, 1);
                break;
            case "wl_seat" when _seat is null:
                _seat = Bind(name, WaylandProtocols.Seat, Math.Min(version, 5), OnSeatEvent);
                break;
            case "wl_output":
                AddOutput(name, Math.Min(version, 4));
                break;
        }
    }

    private WaylandProxy Bind(uint name, nint iface, uint version, WaylandEventHandler? events = null) =>
        new(_registry.CreateVersioned(0, iface, version,
            WlArgument.Uint(name), WlArgument.Object(((WlInterface*)iface)->Name), WlArgument.Uint(version), WlArgument.NewId), events);

    private void AddOutput(uint name, uint version)
    {
        var output = new WaylandOutput(name);
        output.Proxy = Bind(name, WaylandProtocols.Output, version, (opcode, args) => OnOutputEvent(output, opcode, args));
        _outputs.Add(output);
        AddXdgOutput(output);
    }

    private void AddXdgOutput(WaylandOutput output)
    {
        if (_xdgOutputs is null || output.XdgOutput is not null || output.Proxy is null)
        {
            return;
        }

        output.XdgOutput = new WaylandProxy(_xdgOutputs.Create(1, WaylandProtocols.XdgOutput, WlArgument.NewId, WlArgument.Object(output.Proxy.Handle)),
            (opcode, args) => OnXdgOutputEvent(output, opcode, args));
    }

    private void OnOutputEvent(WaylandOutput output, uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case 0: // geometry: x, y, physical size, subpixel, make, model, transform
                output.Transform = args[7].I;
                break;
            case 1 when (args[0].U & 1) != 0: // mode, the current one
                output.ModeWidth = args[1].I;
                output.ModeHeight = args[2].I;
                break;
            case 2: // done
                OutputsChanged();
                break;
            case 3:
                output.Scale = Math.Max(1, args[0].I);
                break;
            case 4:
                output.Name = Marshal.PtrToStringUTF8(args[0].S);
                break;
        }
    }

    private void OnXdgOutputEvent(WaylandOutput output, uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case 0:
                output.X = args[0].I;
                output.Y = args[1].I;
                output.HasLogicalLayout = true;
                break;
            case 1:
                output.LogicalWidth = args[0].I;
                output.LogicalHeight = args[1].I;
                output.HasLogicalLayout = true;
                break;
            case 2 when output.XdgOutput?.Version < 3: // v3 sends wl_output.done instead
                OutputsChanged();
                break;
            case 3:
                output.Name ??= Marshal.PtrToStringUTF8(args[0].S);
                break;
        }
    }

    private void RemoveOutput(uint name)
    {
        if (_outputs.Find(o => o.RegistryName == name) is not { } output)
        {
            return;
        }

        _outputs.Remove(output);
        output.XdgOutput?.Destroy(0);
        output.Proxy?.Destroy(output.Proxy.Version >= 3 ? 0 : null);
        if (_output == output)
        {
            DestroySurface();
        }

        OutputsChanged();
    }

    /// <summary>A display was added, removed or changed: put the overlay where its saved position says.</summary>
    private void OutputsChanged()
    {
        if (_thread is not null && _frame is { } frame && !_dragging)
        {
            _placedFrom = null;
            Apply(frame);
        }
    }

    /// <summary>The display at the top-left of the layout, which is where most desktops put the primary one.</summary>
    private WaylandOutput? PrimaryOutput =>
        _outputs.Where(o => o.Width > 0).OrderBy(o => o.X != 0 || o.Y != 0).FirstOrDefault();
}