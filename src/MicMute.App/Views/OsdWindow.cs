using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MicMute.App.Services;
using MicMute.Core.Config;
using MicMute.Core.Platform;

namespace MicMute.App.Views;

/// <summary>
/// MicMute's own on-screen display: a rounded pill with a state-colored icon, used where the desktop
/// has no OSD of its own (Windows, macOS, X11) or when a custom position is set.
/// </summary>
internal sealed class OsdWindow : Window
{
    private static readonly IBrush s_mutedAccent = new SolidColorBrush(Color.Parse("#E5484D"));
    private static readonly IBrush s_liveAccent = new SolidColorBrush(Color.Parse("#30A46C"));
    private static readonly IBrush s_infoAccent = new SolidColorBrush(Color.Parse("#FF572D"));
    private static readonly Geometry s_mic = Geometry.Parse("M12,2A3,3 0 0,1 15,5V11A3,3 0 0,1 12,14A3,3 0 0,1 9,11V5A3,3 0 0,1 12,2M19,11C19,14.53 16.39,17.44 13,17.93V21H11V17.93C7.61,17.44 5,14.53 5,11H7A5,5 0 0,0 12,16A5,5 0 0,0 17,11H19Z");
    private static readonly Geometry s_micOff = Geometry.Parse("M19,11C19,12.19 18.66,13.3 18.1,14.28L16.87,13.05C17.14,12.43 17.3,11.74 17.3,11H19M15,11.16L9,5.18V5A3,3 0 0,1 12,2A3,3 0 0,1 15,5V11L15,11.16M4.27,3L21,19.73L19.73,21L15.54,16.81C14.77,17.27 13.91,17.58 13,17.72V21H11V17.72C7.72,17.23 5,14.41 5,11H6.7C6.7,14 9.24,16.1 12,16.1C12.81,16.1 13.6,15.91 14.31,15.58L12.65,13.92L12,14A3,3 0 0,1 9,11V10.28L3,4.27L4.27,3Z");

    private readonly Border _card;
    private readonly Border _iconCircle;
    private readonly PathIcon _icon;
    private readonly TextBlock _text;
    private readonly DispatcherTimer _hideTimer = new() { Interval = TimeSpan.FromMilliseconds(1100) };
    private TaskCompletionSource<ScreenPosition?>? _pick;

    public OsdWindow()
    {
        WindowDecorations = WindowDecorations.None;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        Title = "MicMute OSD";

        _icon = new PathIcon { Width = 18, Height = 18, Foreground = Brushes.White };
        _iconCircle = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Child = _icon };
        _text = new TextBlock { FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis };
        _card = new Border
        {
            CornerRadius = new CornerRadius(26),
            Padding = new Thickness(8, 8, 22, 8),
            Margin = new Thickness(14),
            MinWidth = 200,
            BorderThickness = new Thickness(1),
            BoxShadow = BoxShadows.Parse("0 6 24 0 #40000000"),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { _iconCircle, _text } },
            Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(140) }],
        };
        Content = _card;

        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            _card.Opacity = 0;
            DispatcherTimer.RunOnce(Hide, TimeSpan.FromMilliseconds(160));
        };
    }

    public void ShowMessage(OsdRequest request)
    {
        if (_pick is not null)
            return;
        Apply(request.Text, request.Accent, request.DarkTheme);
        PositionFor(request.Options.Position);
        _card.Opacity = 1;
        if (!IsVisible)
        {
            Show();
            WindowTweaks.MakeFloating(this, clickThrough: true);
        }
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void Apply(string text, OsdAccent accent, bool dark)
    {
        _text.Text = text;
        _text.Foreground = dark ? Brushes.White : new SolidColorBrush(Color.Parse("#1B1B1F"));
        _card.Background = new SolidColorBrush(dark ? Color.Parse("#F01F1F23") : Color.Parse("#F7FBFBFD"));
        _card.BorderBrush = new SolidColorBrush(dark ? Color.Parse("#22FFFFFF") : Color.Parse("#18000000"));
        _iconCircle.Background = accent switch
        {
            OsdAccent.Muted => s_mutedAccent,
            OsdAccent.Unmuted => s_liveAccent,
            _ => s_infoAccent,
        };
        _icon.Data = accent == OsdAccent.Muted ? s_micOff : s_mic;
    }

    private void PositionFor(ScreenPosition? position)
    {
        var screen = Screens.Primary ?? Screens.All.FirstOrDefault();
        if (screen is null)
            return;
        var area = screen.WorkingArea;
        var size = _card.DesiredSize.Width > 0 ? new Size(_card.DesiredSize.Width + 28, _card.DesiredSize.Height + 28) : new Size(280, 80);
        var scale = screen.Scaling;
        var width = (int)(size.Width * scale);
        var height = (int)(size.Height * scale);
        if (position is { } p && p.X is >= 0 and <= 1 && p.Y is >= 0 and <= 1)
            Position = new PixelPoint(area.X + (int)(p.X * area.Width), area.Y + (int)(p.Y * area.Height));
        else
            Position = new PixelPoint(area.X + ((area.Width - width) / 2), area.Y + (int)(area.Height * 0.88) - (height / 2)); // v1: bottom center
    }

    /// <summary>Draggable OSD to choose a position: drag it, then press Enter (or right-click). Esc cancels.</summary>
    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool dark)
    {
        _pick?.TrySetResult(null);
        _pick = new TaskCompletionSource<ScreenPosition?>();
        _hideTimer.Stop();
        Apply("Drag me · Enter to save · Esc to cancel", OsdAccent.Info, dark);
        PositionFor(current.Position);
        _card.Opacity = 1;
        ShowActivated = true;
        Show();
        WindowTweaks.MakeFloating(this, clickThrough: false);
        Activate();
        return _pick.Task;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_pick is null)
            return;
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            FinishPick(save: true);
        else
            BeginMoveDrag(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_pick is null)
            return;
        if (e.Key == Avalonia.Input.Key.Enter)
            FinishPick(save: true);
        else if (e.Key == Avalonia.Input.Key.Escape)
            FinishPick(save: false);
    }

    private void FinishPick(bool save)
    {
        var tcs = _pick;
        _pick = null;
        ShowActivated = false;
        ScreenPosition? result = null;
        if (save && (Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen)
        {
            var area = screen.WorkingArea;
            result = new ScreenPosition
            {
                DisplayId = screen.DisplayName,
                X = Math.Clamp((Position.X - area.X) / (double)area.Width, 0, 1),
                Y = Math.Clamp((Position.Y - area.Y) / (double)area.Height, 0, 1),
            };
        }
        Hide();
        tcs?.TrySetResult(result);
    }
}

/// <summary><see cref="IOsdService"/> on top of <see cref="OsdWindow"/>; safe to call from any thread.</summary>
internal sealed class AvaloniaOsd : IOsdService
{
    private OsdWindow? _window;

    public bool HasSystemOsd => false;

    private OsdWindow Window => _window ??= new OsdWindow();

    public void Show(OsdRequest request) => Dispatcher.UIThread.Post(() => Window.ShowMessage(request));

    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme) =>
        Dispatcher.UIThread.InvokeAsync(() => Window.PickPositionAsync(current, darkTheme));

    public void Dispose() => Dispatcher.UIThread.Post(() => _window?.Close());
}

/// <summary>Always-on-top overlay window (Windows, macOS, X11/XWayland).</summary>
internal sealed class OverlayWindow : Window
{
    private readonly Border _frame;
    private readonly PathIcon _icon;
    private readonly Image _customIcon;
    private readonly Ellipse _dot;
    private OverlayConfig? _config;
    private MicState _state;
    private bool _locked = true;
    private bool _userHidden;
    private string? _muteIconPath;
    private string? _unmuteIconPath;

    public OverlayWindow()
    {
        WindowDecorations = WindowDecorations.None;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        Title = "MicMute overlay";

        _icon = new PathIcon();
        _customIcon = new Image { IsVisible = false };
        _dot = new Ellipse { Fill = new SolidColorBrush(Color.Parse("#22C55E")), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsVisible = false };
        _frame = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(5), Child = new Panel { Children = { _icon, _customIcon, _dot } } };
        Content = _frame;
        PositionChanged += (_, _) =>
        {
            if (!_locked)
                SavePosition();
        };
    }

    public event Action? PositionsChanged;

    public void Configure(OverlayConfig config, MicState state, string? muteIcon, string? unmuteIcon)
    {
        _config = config;
        _state = state;
        _muteIconPath = muteIcon;
        _unmuteIconPath = unmuteIcon;
        _userHidden = false;
        Redraw();
        RestorePosition();
    }

    public void SetState(MicState state)
    {
        _state = state;
        Redraw();
    }

    public void SetActivity(bool active)
    {
        _dot.IsVisible = active && _state == MicState.Online && _config?.ActivityIndicator.Enabled == true;
    }

    public void ToggleVisible()
    {
        _userHidden = !_userHidden;
        Redraw();
    }

    public void ToggleLock()
    {
        _locked = !_locked;
        _userHidden = false;
        Redraw();
        WindowTweaks.MakeFloating(this, clickThrough: _locked);
        if (_locked)
            SavePosition();
    }

    private void Redraw()
    {
        if (_config is not { } config)
        {
            Hide();
            return;
        }
        var light = config.Theme == OverlayTheme.Light;
        var muted = _state == MicState.Muted;
        _icon.Width = _icon.Height = config.Size;
        _icon.Data = Geometry.Parse(muted
            ? "M19,11C19,12.19 18.66,13.3 18.1,14.28L16.87,13.05C17.14,12.43 17.3,11.74 17.3,11H19M15,11.16L9,5.18V5A3,3 0 0,1 12,2A3,3 0 0,1 15,5V11L15,11.16M4.27,3L21,19.73L19.73,21L15.54,16.81C14.77,17.27 13.91,17.58 13,17.72V21H11V17.72C7.72,17.23 5,14.41 5,11H6.7C6.7,14 9.24,16.1 12,16.1C12.81,16.1 13.6,15.91 14.31,15.58L12.65,13.92L12,14A3,3 0 0,1 9,11V10.28L3,4.27L4.27,3Z"
            : "M12,2A3,3 0 0,1 15,5V11A3,3 0 0,1 12,14A3,3 0 0,1 9,11V5A3,3 0 0,1 12,2M19,11C19,14.53 16.39,17.44 13,17.93V21H11V17.93C7.61,17.44 5,14.53 5,11H7A5,5 0 0,0 12,16A5,5 0 0,0 17,11H19Z");
        _icon.Foreground = muted ? new SolidColorBrush(Color.Parse("#E5484D")) : new SolidColorBrush(light ? Color.Parse("#1B1B1F") : Colors.White);
        var custom = muted ? _muteIconPath : _unmuteIconPath;
        _customIcon.IsVisible = custom is not null && File.Exists(custom);
        _icon.IsVisible = !_customIcon.IsVisible;
        if (_customIcon.IsVisible)
        {
            _customIcon.Source = new Avalonia.Media.Imaging.Bitmap(custom!);
            _customIcon.Width = _customIcon.Height = config.Size;
        }
        _dot.Width = _dot.Height = Math.Max(6, (config.Size + 10) / 6.0);
        _frame.Background = _locked ? Brushes.Transparent : new SolidColorBrush(light ? Color.Parse("#EFF3F3F3") : Color.Parse("#EF232323"));

        var visible = !_userHidden && (!_locked || config.ShowWhen == OverlayShowWhen.Always
            || (config.ShowWhen == OverlayShowWhen.Muted) == muted);
        if (visible && !IsVisible)
        {
            Show();
            WindowTweaks.MakeFloating(this, clickThrough: _locked);
        }
        else if (!visible && IsVisible)
        {
            Hide();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!_locked)
            BeginMoveDrag(e);
    }

    private void RestorePosition()
    {
        if (_config is null)
            return;
        foreach (var saved in _config.Positions)
        {
            var screen = Screens.All.FirstOrDefault(s => s.DisplayName == saved.DisplayId || (saved.DisplayId is not null && s.DisplayName is { } n && saved.DisplayId.Contains(n, StringComparison.OrdinalIgnoreCase)));
            if (screen is null && saved.DisplayId is not null)
                continue;
            screen ??= Screens.Primary;
            if (screen is null)
                continue;
            var b = screen.Bounds;
            Position = new PixelPoint(b.X + (int)(saved.X * b.Width), b.Y + (int)(saved.Y * b.Height));
            return;
        }
        // v1 default: top-right corner of the primary display (96%, 5%).
        if (Screens.Primary is { } primary)
        {
            var b = primary.Bounds;
            Position = new PixelPoint(b.X + (int)(0.96 * b.Width) - (int)((_config.Size + 10) * primary.Scaling), b.Y + (int)(0.05 * b.Height));
        }
    }

    private void SavePosition()
    {
        if (_config is null || (Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen)
            return;
        var b = screen.Bounds;
        var position = new ScreenPosition
        {
            DisplayId = screen.DisplayName,
            X = Math.Clamp((Position.X - b.X) / (double)b.Width, 0, 1),
            Y = Math.Clamp((Position.Y - b.Y) / (double)b.Height, 0, 1),
        };
        _config.Positions.RemoveAll(p => p.DisplayId == position.DisplayId || p.DisplayId is null);
        _config.Positions.Insert(0, position);
        PositionsChanged?.Invoke();
    }
}

/// <summary><see cref="IOverlayService"/> on top of <see cref="OverlayWindow"/>; safe to call from any thread.</summary>
internal sealed class AvaloniaOverlay : IOverlayService
{
    private OverlayWindow? _window;

    public bool IsSupported => true;

    public string? UnsupportedReason => null;

    public event Action? PositionsChanged;

    private OverlayWindow Window
    {
        get
        {
            if (_window is null)
            {
                _window = new OverlayWindow();
                _window.PositionsChanged += () => PositionsChanged?.Invoke();
            }
            return _window;
        }
    }

    public void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon) =>
        Dispatcher.UIThread.Post(() => Window.Configure(config, state, customMuteIcon, customUnmuteIcon));

    public void Hide() => Dispatcher.UIThread.Post(() => _window?.Hide());

    public void SetState(MicState state) => Dispatcher.UIThread.Post(() => _window?.SetState(state));

    public void SetActivity(bool active) => Dispatcher.UIThread.Post(() => _window?.SetActivity(active));

    public void ToggleVisible() => Dispatcher.UIThread.Post(() => _window?.ToggleVisible());

    public void ToggleLock() => Dispatcher.UIThread.Post(() => _window?.ToggleLock());

    public void Dispose() => Dispatcher.UIThread.Post(() => _window?.Close());
}
