using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using MicMute.Core.Hotkeys;

namespace MicMute.App.Controls;

/// <summary>
/// One controller button in a hotkey, in place of a keycap: a face button with its brand's mark,
/// a shoulder or trigger shaped like one, a D-pad with the direction lit, or a labelled pill. The
/// button's name is its tooltip and accessible name.
/// </summary>
internal sealed class GamepadGlyph : Control
{
    public static readonly StyledProperty<Key> ButtonProperty =
        AvaloniaProperty.Register<GamepadGlyph, Key>(nameof(Button));

    public static readonly StyledProperty<GamepadLayout> LayoutProperty =
        AvaloniaProperty.Register<GamepadGlyph, GamepadLayout>(nameof(Layout));

    private const double GlyphHeight = 30;
    private const double FontSize = 11.5;

    /// <summary>
    /// A controller looks the same in right-to-left languages, so the drawing isn't mirrored. Colors
    /// come from the theme, so a theme switch redraws.
    /// </summary>
    public GamepadGlyph()
    {
        FlowDirection = FlowDirection.LeftToRight;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    static GamepadGlyph()
    {
        AffectsMeasure<GamepadGlyph>(ButtonProperty, LayoutProperty);
        AffectsRender<GamepadGlyph>(ButtonProperty, LayoutProperty);
    }

    public Key Button
    {
        get => GetValue(ButtonProperty);
        set => SetValue(ButtonProperty, value);
    }

    public GamepadLayout Layout
    {
        get => GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var key = Button;
        var width = GamepadPainter.IsFace(key) || GamepadPainter.IsDpad(key) || GamepadPainter.IsStick(key) ? GlyphHeight
            : GamepadPainter.IsShoulder(key) || GamepadPainter.IsTrigger(key) ? 42
            : Math.Max(34, GamepadPainter.TextWidth(GamepadLabels.Label(key, Layout), FontSize) + 20);
        return new Size(width, GlyphHeight);
    }

    public override void Render(DrawingContext context)
    {
        var palette = GamepadPainter.Palette.For(ActualThemeVariant == ThemeVariant.Dark);
        var key = Button;
        var layout = Layout;
        var bounds = new Rect(Bounds.Size);
        var label = GamepadLabels.Label(key, layout);
        if (GamepadPainter.IsFace(key))
        {
            GamepadPainter.Face(context, key, layout, new Point(bounds.Center.X, bounds.Center.Y - 1), (GlyphHeight / 2) - 2, palette, pressed: false, raised: true);
        }
        else if (GamepadPainter.IsDpad(key))
        {
            GamepadPainter.Dpad(context, new Point(bounds.Center.X, bounds.Center.Y - 1), GlyphHeight - 4, palette, k => k == key, raised: true);
        }
        else if (GamepadPainter.IsStick(key))
        {
            GamepadPainter.Stick(context, bounds.Center, (GlyphHeight / 2) - 1, label, palette, pressed: false);
        }
        else if (GamepadPainter.IsShoulder(key))
        {
            // Bumpers: a wide button rounded on top, like the controller's edge.
            GamepadPainter.Pill(context, new Rect(1, 6, bounds.Width - 2, 18), new CornerRadius(9, 9, 4, 4), label, FontSize, palette, pressed: false, raised: true);
        }
        else if (GamepadPainter.IsTrigger(key))
        {
            // Triggers: taller, curved on top.
            GamepadPainter.Pill(context, new Rect(4, 1, bounds.Width - 8, 26), new CornerRadius(12, 12, 5, 5), label, FontSize, palette, pressed: false, raised: true);
        }
        else
        {
            GamepadPainter.Pill(context, new Rect(1, 5, bounds.Width - 2, 20), new CornerRadius(10), label, FontSize, palette, pressed: false, raised: true);
        }
    }
}