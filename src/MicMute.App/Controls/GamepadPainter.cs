using Avalonia;
using Avalonia.Media;
using MicMute.Core.Hotkeys;
using System.Globalization;

namespace MicMute.App.Controls;

/// <summary>
/// Draws controller buttons the way each brand prints them: PlayStation's colored shapes, Xbox's
/// colored letters, Nintendo's plain letters, and for other controllers a diamond that marks which
/// of the four face buttons it is. Shared by <see cref="GamepadGlyph"/> and <see cref="GamepadView"/>.
/// </summary>
internal static class GamepadPainter
{
    private static readonly Color PsCross = Color.Parse("#4A8FE7");
    private static readonly Color PsCircle = Color.Parse("#E5484D");
    private static readonly Color PsSquare = Color.Parse("#D16AD1");
    private static readonly Color PsTriangle = Color.Parse("#22B07D");
    private static readonly Color XboxA = Color.Parse("#3FA34D");
    private static readonly Color XboxB = Color.Parse("#E5484D");
    private static readonly Color XboxX = Color.Parse("#3B82F6");
    private static readonly Color XboxY = Color.Parse("#E0A208");

    public static readonly Color Accent = Color.Parse("#FF572D");

    /// <summary>The colors of one theme.</summary>
    public sealed record Palette(IBrush Cap, IBrush CapEdge, IPen CapStroke, IBrush Text, IBrush Body, IPen BodyStroke, IBrush Well)
    {
        public static Palette For(bool dark) => dark ? Dark : Light;

        private static readonly Palette Light = new(
            new SolidColorBrush(Color.Parse("#FFFFFF")),
            new SolidColorBrush(Color.Parse("#29000000")),
            new Pen(new SolidColorBrush(Color.Parse("#26000000")), 1),
            new SolidColorBrush(Color.Parse("#18181B")),
            new SolidColorBrush(Color.Parse("#E6E6EC")),
            new Pen(new SolidColorBrush(Color.Parse("#1F000000")), 1),
            new SolidColorBrush(Color.Parse("#D4D4DC")));

        private static readonly Palette Dark = new(
            new SolidColorBrush(Color.Parse("#3A3A42")),
            new SolidColorBrush(Color.Parse("#40FFFFFF")),
            new Pen(new SolidColorBrush(Color.Parse("#2EFFFFFF")), 1),
            new SolidColorBrush(Color.Parse("#F4F4F6")),
            new SolidColorBrush(Color.Parse("#2A2A30")),
            new Pen(new SolidColorBrush(Color.Parse("#24FFFFFF")), 1),
            new SolidColorBrush(Color.Parse("#1E1E23")));
    }

    public static bool IsFace(Key key) => key is Key.GamepadSouth or Key.GamepadEast or Key.GamepadWest or Key.GamepadNorth;

    public static bool IsDpad(Key key) => key is >= Key.GamepadDpadUp and <= Key.GamepadDpadRight;

    public static bool IsStick(Key key) => key is Key.GamepadLeftStick or Key.GamepadRightStick;

    public static bool IsShoulder(Key key) => key is Key.GamepadLeftShoulder or Key.GamepadRightShoulder;

    public static bool IsTrigger(Key key) => key is Key.GamepadLeftTrigger or Key.GamepadRightTrigger;

    /// <summary>A round face button with its brand's mark; filled with the accent when pressed.</summary>
    public static void Face(DrawingContext context, Key key, GamepadLayout layout, Point center, double radius, Palette palette, bool pressed, bool raised)
    {
        if (pressed)
        {
            context.DrawEllipse(new SolidColorBrush(Accent, 0.28), null, center, radius + 4, radius + 4);
        }
        else if (raised)
        {
            context.DrawEllipse(palette.CapEdge, null, center + new Point(0, 1.5), radius, radius);
        }

        context.DrawEllipse(pressed ? new SolidColorBrush(Accent) : palette.Cap, pressed ? null : palette.CapStroke, center, radius, radius);
        IBrush? ink = pressed ? Brushes.White : null;
        switch (layout)
        {
            case GamepadLayout.PlayStation:
                PlayStationMark(context, key, center, radius * 0.48, ink ?? new SolidColorBrush(PlayStationColor(key)));
                break;
            case GamepadLayout.Xbox:
                Label(context, GamepadLabels.Label(key, layout), center, radius * 1.05, ink ?? new SolidColorBrush(XboxColor(key)), FontWeight.Bold);
                break;
            case GamepadLayout.Nintendo:
                Label(context, GamepadLabels.Label(key, layout), center, radius * 1.05, ink ?? palette.Text, FontWeight.Bold);
                break;
            default:
                PositionMark(context, key, center, radius * 0.5, ink ?? new SolidColorBrush(Accent), palette);
                break;
        }
    }

    /// <summary>Cross, circle, square or triangle, drawn as strokes.</summary>
    private static void PlayStationMark(DrawingContext context, Key key, Point c, double r, IBrush brush)
    {
        var pen = new Pen(brush, Math.Max(1.4, r * 0.32), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        switch (key)
        {
            case Key.GamepadSouth:
                var d = r * 0.82;
                context.DrawLine(pen, c + new Point(-d, -d), c + new Point(d, d));
                context.DrawLine(pen, c + new Point(-d, d), c + new Point(d, -d));
                break;
            case Key.GamepadEast:
                context.DrawEllipse(null, pen, c, r * 0.95, r * 0.95);
                break;
            case Key.GamepadWest:
                var s = r * 0.8;
                context.DrawRectangle(null, pen, new Rect(c.X - s, c.Y - s, s * 2, s * 2), r * 0.1, r * 0.1);
                break;
            case Key.GamepadNorth:
                var geometry = new StreamGeometry();
                using (var g = geometry.Open())
                {
                    g.BeginFigure(c + new Point(0, -r * 1.0), true);
                    g.LineTo(c + new Point(r * 0.95, r * 0.72));
                    g.LineTo(c + new Point(-r * 0.95, r * 0.72));
                    g.EndFigure(true);
                }

                context.DrawGeometry(null, pen, geometry);
                break;
        }
    }

    /// <summary>Four dots in a diamond with the pressed position filled: brand-free and still clear.</summary>
    private static void PositionMark(DrawingContext context, Key key, Point c, double r, IBrush active, Palette palette)
    {
        var dot = r * 0.42;
        (Key Key, Point Offset)[] dots =
        [
            (Key.GamepadNorth, new Point(0, -r)), (Key.GamepadEast, new Point(r, 0)),
            (Key.GamepadSouth, new Point(0, r)), (Key.GamepadWest, new Point(-r, 0)),
        ];
        foreach (var (position, offset) in dots)
        {
            var on = position == key;
            context.DrawEllipse(on ? active : null, on ? null : new Pen(palette.Text, 1), c + offset, on ? dot * 1.25 : dot * 0.75, on ? dot * 1.25 : dot * 0.75);
        }
    }

    /// <summary>A plus-shaped D-pad with the pressed arms filled.</summary>
    public static void Dpad(DrawingContext context, Point c, double size, Palette palette, Func<Key, bool> pressed, bool raised)
    {
        var arm = size * 0.34;
        var half = size / 2;
        var geometry = DpadGeometry(c, half, arm);
        if (raised)
        {
            using (context.PushTransform(Matrix.CreateTranslation(0, 1.5)))
            {
                context.DrawGeometry(palette.CapEdge, null, geometry);
            }
        }

        context.DrawGeometry(palette.Cap, palette.CapStroke, geometry);
        var accent = new SolidColorBrush(Accent);
        var inset = 1.5;
        (Key Key, Rect Rect)[] arms =
        [
            (Key.GamepadDpadUp, new Rect(c.X - (arm / 2) + inset, c.Y - half + inset, arm - (inset * 2), half - (arm / 2))),
            (Key.GamepadDpadDown, new Rect(c.X - (arm / 2) + inset, c.Y + (arm / 2) - inset, arm - (inset * 2), half - (arm / 2))),
            (Key.GamepadDpadLeft, new Rect(c.X - half + inset, c.Y - (arm / 2) + inset, half - (arm / 2), arm - (inset * 2))),
            (Key.GamepadDpadRight, new Rect(c.X + (arm / 2) - inset, c.Y - (arm / 2) + inset, half - (arm / 2), arm - (inset * 2))),
        ];
        foreach (var (key, rect) in arms)
        {
            if (pressed(key))
            {
                context.DrawRectangle(accent, null, rect, 2, 2);
            }
        }
    }

    private static StreamGeometry DpadGeometry(Point c, double half, double arm)
    {
        var a = arm / 2;
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(new Point(c.X - a, c.Y - half), true);
        g.LineTo(new Point(c.X + a, c.Y - half));
        g.LineTo(new Point(c.X + a, c.Y - a));
        g.LineTo(new Point(c.X + half, c.Y - a));
        g.LineTo(new Point(c.X + half, c.Y + a));
        g.LineTo(new Point(c.X + a, c.Y + a));
        g.LineTo(new Point(c.X + a, c.Y + half));
        g.LineTo(new Point(c.X - a, c.Y + half));
        g.LineTo(new Point(c.X - a, c.Y + a));
        g.LineTo(new Point(c.X - half, c.Y + a));
        g.LineTo(new Point(c.X - half, c.Y - a));
        g.LineTo(new Point(c.X - a, c.Y - a));
        g.EndFigure(true);
        return geometry;
    }

    /// <summary>
    /// A rounded button (shoulder, trigger, Start…) with an optional label, centered at labelY when
    /// part of the pill hides behind something.
    /// </summary>
    public static void Pill(DrawingContext context, Rect rect, CornerRadius corners, string? label, double fontSize, Palette palette, bool pressed, bool raised, double? labelY = null)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            RoundedRect(g, rect, corners);
        }

        if (pressed)
        {
            using (context.PushTransform(Matrix.CreateTranslation(-rect.Center.X, -rect.Center.Y) * Matrix.CreateScale(1 + (6 / rect.Width), 1 + (6 / rect.Height)) * Matrix.CreateTranslation(rect.Center.X, rect.Center.Y)))
            {
                context.DrawGeometry(new SolidColorBrush(Accent, 0.28), null, geometry);
            }
        }
        else if (raised)
        {
            using (context.PushTransform(Matrix.CreateTranslation(0, 1.5)))
            {
                context.DrawGeometry(palette.CapEdge, null, geometry);
            }
        }

        context.DrawGeometry(pressed ? new SolidColorBrush(Accent) : palette.Cap, pressed ? null : palette.CapStroke, geometry);
        if (label is not null)
        {
            Label(context, label, new Point(rect.Center.X, labelY ?? rect.Center.Y), fontSize, pressed ? Brushes.White : palette.Text, FontWeight.SemiBold);
        }
    }

    /// <summary>A thumbstick seen from above: a well with the stick's cap, which "clicks" in the accent.</summary>
    public static void Stick(DrawingContext context, Point c, double radius, string? label, Palette palette, bool pressed)
    {
        context.DrawEllipse(palette.Well, palette.BodyStroke, c, radius, radius);
        var cap = radius * 0.72;
        if (pressed)
        {
            context.DrawEllipse(new SolidColorBrush(Accent, 0.28), null, c, cap + 3.5, cap + 3.5);
        }

        context.DrawEllipse(pressed ? new SolidColorBrush(Accent) : palette.Cap, pressed ? null : palette.CapStroke, c, cap, cap);
        context.DrawEllipse(null, new Pen(pressed ? Brushes.White : palette.CapEdge, 1), c, cap * 0.62, cap * 0.62);
        if (label is not null)
        {
            Label(context, label, c, cap * 0.62, pressed ? Brushes.White : palette.Text, FontWeight.SemiBold);
        }
    }

    public static void Label(DrawingContext context, string text, Point center, double fontSize, IBrush brush, FontWeight weight)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, weight), fontSize, brush);
        context.DrawText(formatted, new Point(center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
    }

    public static double TextWidth(string text, double fontSize) =>
        new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold), fontSize, Brushes.Black).Width;

    public static void RoundedRect(StreamGeometryContext g, Rect r, CornerRadius c)
    {
        g.BeginFigure(new Point(r.Left + c.TopLeft, r.Top), true);
        g.LineTo(new Point(r.Right - c.TopRight, r.Top));
        g.ArcTo(new Point(r.Right, r.Top + c.TopRight), new Size(c.TopRight, c.TopRight), 0, false, SweepDirection.Clockwise);
        g.LineTo(new Point(r.Right, r.Bottom - c.BottomRight));
        g.ArcTo(new Point(r.Right - c.BottomRight, r.Bottom), new Size(c.BottomRight, c.BottomRight), 0, false, SweepDirection.Clockwise);
        g.LineTo(new Point(r.Left + c.BottomLeft, r.Bottom));
        g.ArcTo(new Point(r.Left, r.Bottom - c.BottomLeft), new Size(c.BottomLeft, c.BottomLeft), 0, false, SweepDirection.Clockwise);
        g.LineTo(new Point(r.Left, r.Top + c.TopLeft));
        g.ArcTo(new Point(r.Left + c.TopLeft, r.Top), new Size(c.TopLeft, c.TopLeft), 0, false, SweepDirection.Clockwise);
        g.EndFigure(true);
    }

    private static Color PlayStationColor(Key key) => key switch
    {
        Key.GamepadSouth => PsCross,
        Key.GamepadEast => PsCircle,
        Key.GamepadWest => PsSquare,
        _ => PsTriangle,
    };

    private static Color XboxColor(Key key) => key switch
    {
        Key.GamepadSouth => XboxA,
        Key.GamepadEast => XboxB,
        Key.GamepadWest => XboxX,
        _ => XboxY,
    };
}