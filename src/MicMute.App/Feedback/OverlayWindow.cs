using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;

namespace MicMute.App.Feedback;

/// <summary>Always-on-top overlay window (Windows, macOS, X11/XWayland).</summary>
internal sealed class OverlayWindow : Window
{
    private readonly OverlayView _view = new();
    private readonly ScreenLocator _locator;
    private readonly DispatcherTimer _screensSettled = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private OverlayConfig? _config;
    private MicState _state;
    private bool _locked = true;
    private bool _userHidden;
    private int? _countdown;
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

        Content = _view;
        _locator = new ScreenLocator(Screens);
        // Displays that come and go take the overlay along with them. They arrive one by one, and
        // Windows moves windows around itself meanwhile, so wait for it to finish.
        Screens.Changed += (_, _) =>
        {
            _screensSettled.Stop();
            _screensSettled.Start();
        };
        _screensSettled.Tick += (_, _) =>
        {
            _screensSettled.Stop();
            if (_locked)
            {
                RestorePosition();
            }
        };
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
        _countdown = null;
        _view.SetCountdown(null);
        Redraw();
        RestorePosition();
    }

    /// <summary>Hides the overlay until it's configured again: state changes alone don't bring it back.</summary>
    public void Remove()
    {
        _config = null;
        Hide();
    }

    public void SetState(MicState state)
    {
        _state = state;
        Redraw();
    }

    public void SetActivity(bool active)
    {
        _view.SetActivity(active && _state == MicState.Online && _config?.ActivityIndicator.Enabled == true);
    }

    public void SetCountdown(int? seconds)
    {
        var wasCounting = _countdown is not null;
        _countdown = seconds;
        _view.SetCountdown(seconds);
        if (wasCounting != seconds is not null)
        {
            Redraw(); // the countdown can show an overlay that's set to show only while muted
        }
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
        _view.Apply(config, _state, _locked, _muteIconPath, _unmuteIconPath);
        var visible = OverlayView.IsShown(config, _state, _locked, _userHidden, _countdown is not null);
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
            var screen = _locator.Find(saved, _config.Positions);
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
        var identity = _locator.Identity(screen);
        var position = new ScreenPosition
        {
            DisplayId = identity.Id,
            X = Math.Clamp((Position.X - b.X) / (double)b.Width, 0, 1),
            Y = Math.Clamp((Position.Y - b.Y) / (double)b.Height, 0, 1),
        };
        _config.Positions.RemoveAll(p => identity.Replaces(p.DisplayId));
        _config.Positions.Insert(0, position);
        PositionsChanged?.Invoke();
    }
}