using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using MicMute.Core.Hotkeys;

namespace MicMute.App.Controls;

/// <summary>
/// A drawing of a controller in its brand's layout (Xbox and Nintendo put the left stick above the
/// D-pad, PlayStation has a touchpad) whose buttons light up while they're held, so the controllers
/// page shows at once that MicMute sees the controller and which button is which.
/// </summary>
internal sealed class GamepadView : Control
{
    public static readonly StyledProperty<GamepadLayout> LayoutProperty =
        AvaloniaProperty.Register<GamepadView, GamepadLayout>(nameof(Layout));

    public static readonly StyledProperty<IReadOnlyCollection<Key>?> PressedProperty =
        AvaloniaProperty.Register<GamepadView, IReadOnlyCollection<Key>?>(nameof(Pressed));

    public static readonly StyledProperty<bool> IsDimmedProperty =
        AvaloniaProperty.Register<GamepadView, bool>(nameof(IsDimmed));

    /// <summary>The drawing's own coordinates; it's scaled to fit the control.</summary>
    private const double DesignWidth = 220;
    private const double DesignHeight = 146;

    /// <summary>How far the body sits below the top, leaving room for labelled shoulders and triggers.</summary>
    private const double BodyTop = 6;

    private static readonly Geometry Body = Geometry.Parse(
        "M62,24 H158 C186,24 200,36 208,60 L218,104 C222,124 210,136 194,134 C182,133 174,124 166,112 L156,99 H64 " +
        "L54,112 C46,124 38,133 26,134 C10,136 -2,124 2,104 L12,60 C20,36 34,24 62,24 Z");

    /// <summary>
    /// A controller looks the same in right-to-left languages, so the drawing isn't mirrored. Colors
    /// come from the theme, so a theme switch redraws.
    /// </summary>
    public GamepadView()
    {
        FlowDirection = FlowDirection.LeftToRight;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    static GamepadView()
    {
        AffectsRender<GamepadView>(LayoutProperty, PressedProperty, IsDimmedProperty);
    }

    public GamepadLayout Layout
    {
        get => GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    public IReadOnlyCollection<Key>? Pressed
    {
        get => GetValue(PressedProperty);
        set => SetValue(PressedProperty, value);
    }

    /// <summary>Drawn faded, for a controller that isn't connected.</summary>
    public bool IsDimmed
    {
        get => GetValue(IsDimmedProperty);
        set => SetValue(IsDimmedProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsFinite(availableSize.Width) ? Math.Min(availableSize.Width, DesignWidth) : DesignWidth;
        return new Size(width, width * DesignHeight / DesignWidth);
    }

    public override void Render(DrawingContext context)
    {
        var scale = Math.Min(Bounds.Width / DesignWidth, Bounds.Height / DesignHeight);
        var offset = new Point((Bounds.Width - (DesignWidth * scale)) / 2, (Bounds.Height - (DesignHeight * scale)) / 2);
        using var transform = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset.X, offset.Y));
        using var opacity = context.PushOpacity(IsDimmed ? 0.45 : 1);

        var palette = GamepadPainter.Palette.For(ActualThemeVariant == ThemeVariant.Dark);
        var layout = Layout;
        var pressed = Pressed ?? [];
        bool Held(Key key) => pressed.Contains(key);

        // Shoulders peek out above the body and triggers above them, each with its label, so a
        // held R1 can't be mistaken for R2.
        GamepadPainter.Pill(context, new Rect(28, 15, 60, 17), new CornerRadius(7, 7, 2, 2), GamepadLabels.Label(Key.GamepadLeftShoulder, layout), 7, palette, Held(Key.GamepadLeftShoulder), raised: false, labelY: 22.5);
        GamepadPainter.Pill(context, new Rect(132, 15, 60, 17), new CornerRadius(7, 7, 2, 2), GamepadLabels.Label(Key.GamepadRightShoulder, layout), 7, palette, Held(Key.GamepadRightShoulder), raised: false, labelY: 22.5);
        GamepadPainter.Pill(context, new Rect(38, 1, 42, 15), new CornerRadius(7, 7, 2, 2), GamepadLabels.Label(Key.GamepadLeftTrigger, layout), 7, palette, Held(Key.GamepadLeftTrigger), raised: false);
        GamepadPainter.Pill(context, new Rect(140, 1, 42, 15), new CornerRadius(7, 7, 2, 2), GamepadLabels.Label(Key.GamepadRightTrigger, layout), 7, palette, Held(Key.GamepadRightTrigger), raised: false);
        using var body = context.PushTransform(Matrix.CreateTranslation(0, BodyTop));
        context.DrawGeometry(palette.Body, palette.BodyStroke, Body);

        var offsetSticks = layout is GamepadLayout.Xbox or GamepadLayout.Nintendo;
        var dpad = offsetSticks ? new Point(84, 94) : new Point(56, 60);
        var leftStick = offsetSticks ? new Point(56, 60) : new Point(84, 94);
        var rightStick = new Point(136, 94);
        var face = new Point(164, 60);

        if (layout == GamepadLayout.PlayStation)
        {
            GamepadPainter.Pill(context, new Rect(88, 30, 44, 26), new CornerRadius(5), null, 7, palette, Held(Key.GamepadTouchpad), raised: false);
            GamepadPainter.Pill(context, new Rect(76, 32, 6, 13), new CornerRadius(3), null, 7, palette, Held(Key.GamepadBack), raised: false);
            GamepadPainter.Pill(context, new Rect(138, 32, 6, 13), new CornerRadius(3), null, 7, palette, Held(Key.GamepadStart), raised: false);
            Round(new Point(110, 70), 5.5, Key.GamepadGuide);
            GamepadPainter.Pill(context, new Rect(104, 80, 12, 4), new CornerRadius(2), null, 7, palette, Held(Key.GamepadMisc), raised: false);
        }
        else
        {
            GamepadPainter.Pill(context, new Rect(88, 56, 13, 8), new CornerRadius(4), null, 7, palette, Held(Key.GamepadBack), raised: false);
            GamepadPainter.Pill(context, new Rect(119, 56, 13, 8), new CornerRadius(4), null, 7, palette, Held(Key.GamepadStart), raised: false);
            Round(new Point(110, 42), 8, Key.GamepadGuide);
            GamepadPainter.Pill(context, new Rect(104, 68, 12, 5), new CornerRadius(2.5), null, 7, palette, Held(Key.GamepadMisc), raised: false);
        }

        GamepadPainter.Dpad(context, dpad, 30, palette, Held, raised: false);
        GamepadPainter.Stick(context, leftStick, 14, null, palette, Held(Key.GamepadLeftStick));
        GamepadPainter.Stick(context, rightStick, 14, null, palette, Held(Key.GamepadRightStick));

        const double Spread = 15;
        const double Radius = 7.5;
        GamepadPainter.Face(context, Key.GamepadNorth, layout, face + new Point(0, -Spread), Radius, palette, Held(Key.GamepadNorth), raised: false);
        GamepadPainter.Face(context, Key.GamepadEast, layout, face + new Point(Spread, 0), Radius, palette, Held(Key.GamepadEast), raised: false);
        GamepadPainter.Face(context, Key.GamepadSouth, layout, face + new Point(0, Spread), Radius, palette, Held(Key.GamepadSouth), raised: false);
        GamepadPainter.Face(context, Key.GamepadWest, layout, face + new Point(-Spread, 0), Radius, palette, Held(Key.GamepadWest), raised: false);

        void Round(Point center, double radius, Key key)
        {
            var on = Held(key);
            if (on)
            {
                context.DrawEllipse(new SolidColorBrush(GamepadPainter.Accent, 0.28), null, center, radius + 3.5, radius + 3.5);
            }

            context.DrawEllipse(on ? new SolidColorBrush(GamepadPainter.Accent) : palette.Cap, on ? null : palette.CapStroke, center, radius, radius);
        }
    }
}