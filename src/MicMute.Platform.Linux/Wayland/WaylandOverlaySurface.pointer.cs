using MicMute.Core.Config;
using MicMute.Platform.Linux.Wayland.Native;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>
/// Dragging the unlocked overlay. Layer surfaces can't be moved by the compositor, so a drag changes
/// the margins. The pointer's movement comes from the relative-pointer protocol: during a drag,
/// compositors report surface coordinates against where the surface was when the button went down
/// (wlroots, Smithay) or where it is now, and the movement alone is the same either way.
/// </summary>
public sealed unsafe partial class WaylandOverlaySurface
{
    private const uint ButtonLeft = 0x110;
    private const uint CursorMove = 13;
    private WaylandProxy? _pointer, _relativePointer, _cursorShape;
    private bool _pointerInside, _dragging;
    private double _pointerX, _pointerY, _pressX, _pressY;
    private int _dragStartLeft, _dragStartTop;

    /// <summary>
    /// Where the last drag ended, until a frame from the app has it as the latest position. Frames
    /// rendered before the app heard of the drop still carry the old positions and must not move the
    /// overlay back.
    /// </summary>
    private ScreenPosition? _dropped;

    private long _droppedAt;

    /// <summary>How far the pointer moved since the button went down.</summary>
    private double _dragX, _dragY;

    private void OnSeatEvent(uint opcode, WlArgument* args)
    {
        if (opcode != 0 || _seat is null)
        {
            return;
        }

        var hasPointer = (args[0].U & 1) != 0;
        if (hasPointer && _pointer is null)
        {
            _pointer = new WaylandProxy(_seat.Create(0, WaylandProtocols.Pointer, WlArgument.NewId), OnPointerEvent);
            if (_relativePointers is not null)
            {
                _relativePointer = new WaylandProxy(_relativePointers.Create(1, WaylandProtocols.RelativePointer, WlArgument.NewId, WlArgument.Object(_pointer.Handle)),
                    (_, args) => OnRelativeMotion(args[2].Fixed, args[3].Fixed));
            }

            if (_cursorShapes is not null)
            {
                _cursorShape = new WaylandProxy(_cursorShapes.Create(1, WaylandProtocols.CursorShapeDevice, WlArgument.NewId, WlArgument.Object(_pointer.Handle)));
            }
        }
        else if (!hasPointer && _pointer is not null)
        {
            _cursorShape?.Destroy(0);
            _relativePointer?.Destroy(0);
            _pointer.Destroy(_pointer.Version >= 3 ? 1 : null);
            _cursorShape = _relativePointer = _pointer = null;
            _dragging = _pointerInside = false;
        }
    }

    private void OnPointerEvent(uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case 0 when _surface is not null && args[1].O == _surface.Handle: // enter
                _pointerInside = true;
                (_pointerX, _pointerY) = (args[2].Fixed, args[3].Fixed);
                _cursorShape?.Send(1, WlArgument.Uint(args[0].U), WlArgument.Uint(CursorMove));
                break;
            case 1 when _surface is not null && args[1].O == _surface.Handle: // leave (a drag keeps getting motion)
                _pointerInside = false;
                break;
            case 2: // motion
                if (_dragging && _relativePointer is null)
                {
                    // No relative pointer: assume the coordinates count from where the drag started,
                    // as wlroots and Smithay do.
                    (_dragX, _dragY) = (args[1].Fixed - _pressX, args[2].Fixed - _pressY);
                    DragMoved();
                }
                else if (!_dragging)
                {
                    (_pointerX, _pointerY) = (args[1].Fixed, args[2].Fixed);
                }

                break;
            case 3 when args[2].U == ButtonLeft: // button
                if (args[3].U == 1 && _pointerInside && !_clickThrough && _layer is not null)
                {
                    _dragging = true;
                    (_pressX, _pressY) = (_pointerX, _pointerY);
                    (_dragStartLeft, _dragStartTop) = (_left, _top);
                    (_dragX, _dragY) = (0, 0);
                }
                else if (args[3].U == 0 && _dragging)
                {
                    EndDrag();
                }

                break;
        }
    }

    private void OnRelativeMotion(double dx, double dy)
    {
        if (_dragging)
        {
            _dragX += dx;
            _dragY += dy;
            DragMoved();
        }
    }

    private void DragMoved()
    {
        if (_layer is null || _surface is null)
        {
            return;
        }

        var (left, top) = (_left, _top);
        _left = _dragStartLeft + (int)Math.Round(_dragX);
        _top = _dragStartTop + (int)Math.Round(_dragY);
        ClampToOutput();
        if ((left, top) != (_left, _top))
        {
            SetMargins();
            _surface.Send(6);
        }
    }

    private void EndDrag()
    {
        _dragging = false;
        if (_output is null || _frame is not { } frame)
        {
            return;
        }

        // Dropped on another display: the overlay stayed at the edge of its own one during the drag.
        var x = _output.X + _dragStartLeft + _pressX + _dragX;
        var y = _output.Y + _dragStartTop + _pressY + _dragY;
        var target = !_output.Contains(x, y) ? _outputs.Find(o => o.Contains(x, y)) : null;
        if (target is not null)
        {
            DestroySurface();
            _output = target;
            _left = (int)Math.Round(x - _pressX) - target.X;
            _top = (int)Math.Round(y - _pressY) - target.Y;
            ClampToOutput();
        }

        _dropped = new ScreenPosition
        {
            DisplayId = _output.Identity?.Id,
            X = Math.Clamp(_left / (double)Math.Max(1, _output.Width), 0, 1),
            Y = Math.Clamp(_top / (double)Math.Max(1, _output.Height), 0, 1),
        };
        _droppedAt = Environment.TickCount64;
        // Before the scale change, so the app has saved the drop when it renders for the new scale.
        Moved?.Invoke(_dropped, _output.Identity);
        if (target is not null)
        {
            CreateSurface(frame);
            SetScale(target.Scale);
        }
    }
}