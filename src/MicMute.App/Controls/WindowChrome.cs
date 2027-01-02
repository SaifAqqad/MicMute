using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Media;
using MicMute.Platform.Linux.Shell;
using System.Runtime.Versioning;

namespace MicMute.App.Controls;

/// <summary>
/// A title bar drawn inside a window, so a sidebar can run up to the top edge. Windows keeps its
/// caption buttons (drawn by Avalonia, but reported to Windows as the real ones, so snap layouts
/// work), macOS keeps its native traffic lights, and GNOME gets Adwaita-style buttons in the
/// user's button layout. Other Linux desktops keep the window manager's title bar.
/// </summary>
public sealed class WindowChrome
{
    private const TitleBarDecorations AllButtons =
        TitleBarDecorations.MinimizeButton | TitleBarDecorations.MaximizeButton | TitleBarDecorations.CloseButton;

    /// <summary>GNOME's window corner radius (libadwaita's <c>--window-radius</c>).</summary>
    private const double GnomeCornerRadius = 15;

    private readonly Window _window;
    private readonly Panel _root;
    private readonly Border _titleBar;
    private readonly Border _outline;
    private readonly Action<Thickness> _layout;
    private bool _roundCorners;

    /// <param name="root">Paints the window's background; clipped to rounded corners on GNOME.</param>
    /// <param name="titleBar">An empty strip along the top, made the drag area.</param>
    /// <param name="outline">A border above everything else, the outline of rounded corners.</param>
    /// <param name="layout">
    /// Called with the window's decoration margin whenever it changes, to move content out from
    /// under the buttons (see <see cref="ButtonsLeft"/> and <see cref="ButtonsRight"/>).
    /// </param>
    internal WindowChrome(Window window, Panel root, Border titleBar, Border outline, Action<Thickness> layout)
    {
        _window = window;
        _root = root;
        _titleBar = titleBar;
        _outline = outline;
        _layout = layout;
    }

    /// <summary>
    /// Off for the preview renderer, so its pictures look the same on every desktop it runs on.
    /// </summary>
    public static bool DrawsOwnTitleBar { get; set; } = true;

    /// <summary>The top left corner holds window buttons (in screen terms, also right to left).</summary>
    public bool ButtonsLeft { get; private set; }

    /// <summary>The top right corner holds window buttons.</summary>
    public bool ButtonsRight { get; private set; }

    /// <summary>Draws the title bar where this desktop allows it, then lays the window out once.</summary>
    internal void Apply()
    {
        if (!DrawsOwnTitleBar)
        {
            _layout(default);
            return;
        }

        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            WindowDrawnDecorations.SetTitleBarDecorations(_window, AllButtons);
            WindowDecorationProperties.SetElementRole(_titleBar, WindowDecorationsElementRole.TitleBar);
            // Traffic lights stay top left; Avalonia keeps the Windows buttons top right, also in RTL.
            ButtonsLeft = OperatingSystem.IsMacOS();
            ButtonsRight = OperatingSystem.IsWindows();
        }
        else if (!OperatingSystem.IsLinux() || !SetUpGnome())
        {
            _layout(default);
            return;
        }

        _titleBar.IsVisible = true;
        _window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowDecorationMarginProperty)
            {
                Layout(_window.WindowDecorationMargin);
            }
            else if (_roundCorners && (e.Property == Window.WindowStateProperty || e.Property == TopLevel.ActualTransparencyLevelProperty))
            {
                UpdateCorners();
            }
        };
        _window.ExtendClientAreaToDecorationsHint = true;
        Layout(_window.WindowDecorationMargin);
    }

    /// <summary>The strip along the top stays a drag area, and the window lays out its content.</summary>
    private void Layout(Thickness margin)
    {
        _titleBar.Margin = new Thickness(margin.Left, 0, margin.Right, 0);
        _titleBar.Height = margin.Top;
        _layout(margin);
    }

    [SupportedOSPlatform("linux")]
    private bool SetUpGnome()
    {
        if (LinuxSession.Desktop != LinuxDesktop.Gnome)
        {
            return false;
        }

        var layout = WindowButtonLayout.Current;
        ButtonsLeft = layout.Left.Count > 0;
        ButtonsRight = layout.Right.Count > 0;
        var buttons = TitleBarDecorations.None;
        foreach (var button in layout.Left.Concat(layout.Right))
        {
            buttons |= button switch
            {
                WindowButton.Minimize => TitleBarDecorations.MinimizeButton,
                WindowButton.Maximize => TitleBarDecorations.MaximizeButton,
                _ => TitleBarDecorations.CloseButton,
            };
        }

        WindowDrawnDecorations.SetTitleBarDecorations(_window, buttons);
        _window.WindowDecorationsTheme = AdwaitaDecorationsTemplate.CreateTheme(layout);
        // Handled here rather than with the TitleBar role: on X11 that role starts a window move on
        // every press, so double-clicking to maximize would never arrive.
        _titleBar.PointerPressed += OnGnomeTitleBarPressed;
        RoundCorners();
        return true;
    }

    /// <summary>
    /// Rounds the corners like GNOME's own windows: the window turns see-through, and the root
    /// panel (which paints the page) is clipped to a rounded rectangle with a faint outline.
    /// </summary>
    private void RoundCorners()
    {
        _roundCorners = true;
        _window.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        _window.Background = Brushes.Transparent;
        _root.SizeChanged += (_, _) => UpdateCorners();
    }

    /// <summary>Square when maximized or full screen (as GNOME does), or when nothing composites the corners.</summary>
    private void UpdateCorners()
    {
        var round = _window.WindowState == WindowState.Normal && _window.ActualTransparencyLevel == WindowTransparencyLevel.Transparent;
        var radius = round ? GnomeCornerRadius : 0;
        _root.Clip = round ? new RectangleGeometry(new Rect(_root.Bounds.Size), radius, radius) : null;
        _outline.CornerRadius = new CornerRadius(radius);
        _outline.IsVisible = round;
    }

    private void OnGnomeTitleBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (OperatingSystem.IsLinux() && e.GetCurrentPoint(_window).Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed
            && _window.TryGetPlatformHandle() is { HandleDescriptor: "XID", Handle: not 0 } handle)
        {
            var position = _window.PointToScreen(e.GetPosition(_window));
            e.Handled = GnomeWindowMenu.Show(handle.Handle, position.X, position.Y);
            return;
        }

        if (!e.GetCurrentPoint(_window).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            _window.WindowState = _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
        else
        {
            _window.BeginMoveDrag(e);
        }

        e.Handled = true;
    }
}