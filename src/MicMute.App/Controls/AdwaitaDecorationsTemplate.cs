using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using MicMute.Platform.Linux.Desktop;
using System.Runtime.Versioning;
using Path = Avalonia.Controls.Shapes.Path;

namespace MicMute.App.Controls;

/// <summary>
/// GNOME-style title bar buttons for a window that draws its own decorations, placed on the
/// sides and in the order of the user's <c>button-layout</c>. Built in code because that order
/// is only known at run time. Also adds resize grips along the window's edges: the theme draws
/// no frame or shadow, so Avalonia's own grips (which only cover those) have nowhere to go.
/// Styled by <c>MM.AdwaitaDecorations</c>.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class AdwaitaDecorationsTemplate(WindowButtonLayout layout) : IWindowDrawnDecorationsTemplate
{
    /// <summary>How far into the window an edge grip reaches.</summary>
    private const double EdgeGrip = 6;

    /// <summary>Corners get a bigger target, as they're the usual place to grab.</summary>
    private const double CornerGrip = 16;

    /// <summary>A decorations theme for <paramref name="layout"/>, based on <c>MM.AdwaitaDecorations</c>.</summary>
    public static ControlTheme CreateTheme(WindowButtonLayout layout) =>
        new(typeof(WindowDrawnDecorations))
        {
            BasedOn = Find("MM.AdwaitaDecorations") as ControlTheme,
            Setters = { new Setter(WindowDrawnDecorations.TemplateProperty, new AdwaitaDecorationsTemplate(layout)) },
        };

    public TemplateResult<WindowDrawnDecorationsContent> Build()
    {
        var names = new NameScope();
        var bar = new Grid
        {
            Name = "PART_ButtonBar",
            VerticalAlignment = VerticalAlignment.Top,
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            [!Layoutable.HeightProperty] = new TemplateBinding(WindowDrawnDecorations.TitleBarHeightProperty),
        };
        names.Register(bar.Name, bar);
        bar.Children.Add(Side(layout.Left, 0, new Thickness(6, 0, 0, 0), names));
        bar.Children.Add(Side(layout.Right, 2, new Thickness(0, 0, 6, 0), names));
        var grips = ResizeGrips();
        names.Register(grips.Name!, grips);
        names.Complete();

        // The button bar goes on top, so a button wins over the grip it overlaps; elsewhere the
        // bar has no background and presses fall through to the grips.
        var overlay = new Panel { Children = { grips, bar } };
        var content = new WindowDrawnDecorationsContent { Overlay = overlay };
        return new TemplateResult<WindowDrawnDecorationsContent>(content, names);
    }

    object? ITemplate.Build() => Build();

    /// <summary>
    /// Invisible strips with resize roles: on a press, Avalonia asks the window manager to start
    /// the resize. Hidden when maximized or full screen by the theme.
    /// </summary>
    private static Panel ResizeGrips()
    {
        // Left-to-right always: the edges are the window's, not the layout's.
        var panel = new Panel { Name = "PART_ResizeGrips", FlowDirection = FlowDirection.LeftToRight };
        const HorizontalAlignment Left = HorizontalAlignment.Left, Right = HorizontalAlignment.Right, AnyX = HorizontalAlignment.Stretch;
        const VerticalAlignment Top = VerticalAlignment.Top, Bottom = VerticalAlignment.Bottom, AnyY = VerticalAlignment.Stretch;
        // Corners after edges, so they win where the two overlap.
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeN, StandardCursorType.TopSide, AnyX, Top, double.NaN, EdgeGrip));
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeS, StandardCursorType.BottomSide, AnyX, Bottom, double.NaN, EdgeGrip));
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeW, StandardCursorType.LeftSide, Left, AnyY, EdgeGrip, double.NaN));
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeE, StandardCursorType.RightSide, Right, AnyY, EdgeGrip, double.NaN));
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeNW, StandardCursorType.TopLeftCorner, Left, Top, CornerGrip, CornerGrip));
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeNE, StandardCursorType.TopRightCorner, Right, Top, CornerGrip, CornerGrip));
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeSW, StandardCursorType.BottomLeftCorner, Left, Bottom, CornerGrip, CornerGrip));
        panel.Children.Add(Grip(WindowDecorationsElementRole.ResizeSE, StandardCursorType.BottomRightCorner, Right, Bottom, CornerGrip, CornerGrip));
        return panel;
    }

    private static Border Grip(WindowDecorationsElementRole role, StandardCursorType cursor,
        HorizontalAlignment x, VerticalAlignment y, double width, double height)
    {
        // A transparent (not null) background, or the strip isn't hit by the pointer.
        var grip = new Border
        {
            Background = Brushes.Transparent,
            Cursor = new Cursor(cursor),
            HorizontalAlignment = x,
            VerticalAlignment = y,
            Width = width,
            Height = height,
        };
        WindowDecorationProperties.SetElementRole(grip, role);
        return grip;
    }

    private static StackPanel Side(IReadOnlyList<WindowButton> buttons, int column, Thickness margin, NameScope names)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = margin };
        Grid.SetColumn(panel, column);
        foreach (var button in buttons)
        {
            panel.Children.Add(Button(button, names));
        }

        return panel;
    }

    private static Button Button(WindowButton kind, NameScope names)
    {
        var (name, icon, role) = kind switch
        {
            WindowButton.Minimize => ("PART_MinimizeButton", "Icon.WindowMinimize", WindowDecorationsElementRole.MinimizeButton),
            WindowButton.Maximize => ("PART_MaximizeButton", "Icon.WindowMaximize", WindowDecorationsElementRole.MaximizeButton),
            _ => ("PART_CloseButton", "Icon.WindowClose", WindowDecorationsElementRole.CloseButton),
        };
        // A fixed 16-unit canvas, as GNOME's symbolic icons are: stretching would blow up the minimize bar.
        var path = new Path { Width = 16, Height = 16, Stretch = Stretch.None };
        if (kind == WindowButton.Maximize)
        {
            path.Name = "PART_MaximizeIcon";
            names.Register(path.Name, path);
        }

        // Template priority, so the theme's :maximized style can swap in the restore icon.
        path.SetValue(Path.DataProperty, Find(icon) as Geometry, BindingPriority.Template);
        var button = new Button { Name = name, Content = path, Theme = Find("MM.AdwaitaCaptionButton") as ControlTheme };
        path.Bind(Shape.FillProperty, button.GetObservable(TemplatedControl.ForegroundProperty));
        WindowDecorationProperties.SetElementRole(button, role);
        names.Register(name, button);
        return button;
    }

    private static object? Find(string key) =>
        Application.Current is { } app && app.TryFindResource(key, out var value) ? value : null;
}