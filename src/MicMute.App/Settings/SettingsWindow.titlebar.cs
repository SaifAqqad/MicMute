using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Media;
using MicMute.App.Controls;
using MicMute.Platform.Linux.Shell;
using System.Runtime.Versioning;

namespace MicMute.App.Settings;

/// <summary>
/// Title bar drawn inside the window, so the sidebar runs up to the top edge. Windows keeps its
/// caption buttons (drawn by Avalonia, but reported to Windows as the real ones, so snap layouts
/// work), macOS keeps its native traffic lights, and GNOME gets Adwaita-style buttons in the
/// user's button layout. Other Linux desktops keep the window manager's title bar.
/// </summary>
public partial class SettingsWindow
{
    private const TitleBarDecorations AllButtons =
        TitleBarDecorations.MinimizeButton | TitleBarDecorations.MaximizeButton | TitleBarDecorations.CloseButton;

    // Which top corners hold window buttons. Only the column under them needs to move down.
    private bool _buttonsLeft;
    private bool _buttonsRight;

    /// <summary>GNOME's window corner radius (libadwaita's <c>--window-radius</c>).</summary>
    private const double GnomeCornerRadius = 15;

    private bool _roundCorners;

    /// <summary>
    /// Off for the preview renderer, so its pictures look the same on every desktop it runs on.
    /// </summary>
    public static bool DrawsOwnTitleBar { get; set; } = true;

    private void SetUpTitleBar()
    {
        if (!DrawsOwnTitleBar)
        {
            return;
        }

        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            WindowDrawnDecorations.SetTitleBarDecorations(this, AllButtons);
            WindowDecorationProperties.SetElementRole(TitleBar, WindowDecorationsElementRole.TitleBar);
            // Traffic lights stay top left; Avalonia keeps the Windows buttons top right, also in RTL.
            _buttonsLeft = OperatingSystem.IsMacOS();
            _buttonsRight = OperatingSystem.IsWindows();
        }
        else if (!OperatingSystem.IsLinux() || !SetUpGnomeTitleBar())
        {
            return;
        }

        TitleBar.IsVisible = true;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowDecorationMarginProperty)
            {
                LayOutTitleBar(WindowDecorationMargin);
            }
            else if (_roundCorners && (e.Property == WindowStateProperty || e.Property == ActualTransparencyLevelProperty))
            {
                UpdateCorners();
            }
        };
        ExtendClientAreaToDecorationsHint = true;
        LayOutTitleBar(WindowDecorationMargin);
    }

    /// <summary>
    /// Moves the sidebar or the page below the title bar where window buttons would cover them, and
    /// keeps everything out of a drawn window frame. The rest of the strip stays a drag area.
    /// </summary>
    private void LayOutTitleBar(Thickness margin)
    {
        var top = margin.Top;
        var sidebarOnLeft = FlowDirection == Avalonia.Media.FlowDirection.LeftToRight;
        var overSidebar = top > 0 && (sidebarOnLeft ? _buttonsLeft : _buttonsRight);
        var overContent = top > 0 && (sidebarOnLeft ? _buttonsRight : _buttonsLeft);
        Body.Margin = new Thickness(margin.Left, 0, margin.Right, margin.Bottom);
        TitleBar.Margin = new Thickness(margin.Left, 0, margin.Right, 0);
        TitleBar.Height = top;
        SidebarPanel.Margin = new Thickness(14, Math.Max(18, overSidebar ? top : 0), 14, 14);
        ContentScroller.Margin = new Thickness(0, overContent ? top : 0, 0, 0);
        ContentStack.Margin = new Thickness(40, overContent ? 8 : Math.Max(28, top), 40, 40);
    }

    [SupportedOSPlatform("linux")]
    private bool SetUpGnomeTitleBar()
    {
        if (LinuxSession.Desktop != LinuxDesktop.Gnome)
        {
            return false;
        }

        var layout = WindowButtonLayout.Current;
        _buttonsLeft = layout.Left.Count > 0;
        _buttonsRight = layout.Right.Count > 0;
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

        WindowDrawnDecorations.SetTitleBarDecorations(this, buttons);
        WindowDecorationsTheme = AdwaitaDecorationsTemplate.CreateTheme(layout);
        // Handled here rather than with the TitleBar role: on X11 that role starts a window move on
        // every press, so double-clicking to maximize would never arrive.
        TitleBar.PointerPressed += OnGnomeTitleBarPressed;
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
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        Root.SizeChanged += (_, _) => UpdateCorners();
    }

    /// <summary>Square when maximized or full screen (as GNOME does), or when nothing composites the corners.</summary>
    private void UpdateCorners()
    {
        var round = WindowState == WindowState.Normal && ActualTransparencyLevel == WindowTransparencyLevel.Transparent;
        var radius = round ? GnomeCornerRadius : 0;
        Root.Clip = round ? new RectangleGeometry(new Rect(Root.Bounds.Size), radius, radius) : null;
        WindowOutline.CornerRadius = new CornerRadius(radius);
        WindowOutline.IsVisible = round;
    }

    private void OnGnomeTitleBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
        else
        {
            BeginMoveDrag(e);
        }

        e.Handled = true;
    }
}