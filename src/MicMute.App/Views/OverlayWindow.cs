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
            {
                SavePosition();
            }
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
        if (IsVisible)
        {
            Hide(); // unmanaged-ness can only change while hidden (see WindowTweaks.SetUnmanaged)
        }

        Redraw();
        WindowTweaks.MakeFloating(this, clickThrough: _locked);
        if (_locked)
        {
            SavePosition();
        }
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
        // A soft halo in the opposite tone keeps the icon readable on any background: a white icon on
        // a white page, a dark one on a black game. Red reads on both, so it gets the dark halo.
        var halo = !muted && light ? Colors.White : Colors.Black;
        _icon.Effect = _customIcon.Effect = new DropShadowEffect { Color = halo, BlurRadius = 8, OffsetX = 0, OffsetY = 0, Opacity = 0.85 };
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
            // Locked, it's a pure indicator that must never take focus; unlocked, the window manager has to move it.
            WindowTweaks.SetUnmanaged(this, _locked);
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
        {
            BeginMoveDrag(e);
        }
    }

    private void RestorePosition()
    {
        if (_config is null)
        {
            return;
        }

        foreach (var saved in _config.Positions)
        {
            var screen = Screens.All.FirstOrDefault(s => s.DisplayName == saved.DisplayId || (saved.DisplayId is not null && s.DisplayName is { } n && saved.DisplayId.Contains(n, StringComparison.OrdinalIgnoreCase)));
            if (screen is null && saved.DisplayId is not null)
            {
                continue;
            }

            screen ??= Screens.Primary;
            if (screen is null)
            {
                continue;
            }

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
        {
            return;
        }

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