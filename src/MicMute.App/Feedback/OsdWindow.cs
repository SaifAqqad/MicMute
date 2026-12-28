using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Feedback;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Feedback;

/// <summary>
/// MicMute's own on-screen display: a rounded pill with a state-colored icon, used where the desktop
/// has no OSD of its own (Windows, macOS, X11) or when a custom position is set.
/// </summary>
internal sealed class OsdWindow : Window
{
    private static readonly IBrush MutedAccent = new SolidColorBrush(Color.Parse("#E5484D"));
    private static readonly IBrush LiveAccent = new SolidColorBrush(Color.Parse("#30A46C"));
    private static readonly IBrush InfoAccent = new SolidColorBrush(Color.Parse("#FF572D"));
    private static readonly Geometry MicIcon = Geometry.Parse("M12,2A3,3 0 0,1 15,5V11A3,3 0 0,1 12,14A3,3 0 0,1 9,11V5A3,3 0 0,1 12,2M19,11C19,14.53 16.39,17.44 13,17.93V21H11V17.93C7.61,17.44 5,14.53 5,11H7A5,5 0 0,0 12,16A5,5 0 0,0 17,11H19Z");
    private static readonly Geometry MicOffIcon = Geometry.Parse("M19,11C19,12.19 18.66,13.3 18.1,14.28L16.87,13.05C17.14,12.43 17.3,11.74 17.3,11H19M15,11.16L9,5.18V5A3,3 0 0,1 12,2A3,3 0 0,1 15,5V11L15,11.16M4.27,3L21,19.73L19.73,21L15.54,16.81C14.77,17.27 13.91,17.58 13,17.72V21H11V17.72C7.72,17.23 5,14.41 5,11H6.7C6.7,14 9.24,16.1 12,16.1C12.81,16.1 13.6,15.91 14.31,15.58L12.65,13.92L12,14A3,3 0 0,1 9,11V10.28L3,4.27L4.27,3Z");

    private readonly Border _card;
    private readonly Border _iconCircle;
    private readonly PathIcon _icon;
    private readonly TextBlock _text;
    private readonly ScreenLocator _locator;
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
        _locator = new ScreenLocator(Screens);

        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            _card.Opacity = 0;
            DispatcherTimer.RunOnce(() =>
            {
                // A new message during the fade-out made the card visible again: keep it.
                if (_card.Opacity == 0 && _pick is null)
                {
                    Hide();
                }
            }, TimeSpan.FromMilliseconds(160));
        };
    }

    public void ShowMessage(OsdRequest request)
    {
        if (_pick is not null)
        {
            return;
        }

        Apply(request.Text, request.Accent, request.DarkTheme);
        PositionFor(request.Options.Position);
        _card.Opacity = 1;
        if (!IsVisible)
        {
            WindowTweaks.SetUnmanaged(this, true);
            Show();
            WindowTweaks.MakeFloating(this, clickThrough: true);
        }
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void Apply(string text, OsdAccent accent, bool dark)
    {
        FlowDirection = InterfaceLanguage.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _text.Text = text;
        _text.Foreground = dark ? Brushes.White : new SolidColorBrush(Color.Parse("#1B1B1F"));
        _card.Background = new SolidColorBrush(dark ? Color.Parse("#F01F1F23") : Color.Parse("#F7FBFBFD"));
        _card.BorderBrush = new SolidColorBrush(dark ? Color.Parse("#22FFFFFF") : Color.Parse("#18000000"));
        _iconCircle.Background = accent switch
        {
            OsdAccent.Muted => MutedAccent,
            OsdAccent.Unmuted => LiveAccent,
            _ => InfoAccent,
        };
        _icon.Data = accent == OsdAccent.Muted ? MicOffIcon : MicIcon;
    }

    private void PositionFor(ScreenPosition? position)
    {
        var screen = (position is null ? null : _locator.Find(position, [position])) ?? Screens.Primary ?? Screens.All.FirstOrDefault();
        if (screen is null)
        {
            return;
        }

        // Measured here for the text just set: before the first show the card has never been laid
        // out, and afterwards its last size belongs to the previous message.
        _card.Measure(Size.Infinity);
        var size = _card.DesiredSize; // includes the card's margin, the room its shadow needs
        var area = screen.WorkingArea;
        var scale = screen.Scaling;
        var width = (int)(size.Width * scale);
        var height = (int)(size.Height * scale);
        if (position is { } p && p.X is >= 0 and <= 1 && p.Y is >= 0 and <= 1)
        {
            Position = new PixelPoint(area.X + (int)(p.X * area.Width), area.Y + (int)(p.Y * area.Height));
        }
        else
        {
            // v1: bottom center, raised by the shadow margin so the card sits where it always has.
            var lift = (int)(_card.Margin.Bottom * scale);
            Position = new PixelPoint(area.X + ((area.Width - width) / 2), area.Y + (int)(area.Height * 0.88) - (height / 2) - lift);
        }
    }

    /// <summary>Draggable OSD to choose a position: drag it, then press Enter (or right-click). Esc cancels.</summary>
    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool dark)
    {
        _pick?.TrySetResult(null);
        _pick = new TaskCompletionSource<ScreenPosition?>();
        _hideTimer.Stop();
        Apply(Localizer.Current.Get(StringsKeys.osd_drag), OsdAccent.Info, dark);
        PositionFor(current.Position);
        _card.Opacity = 1;
        ShowActivated = true;
        if (IsVisible)
        {
            Hide(); // a message was showing as an unmanaged window, which can't be dragged
        }

        WindowTweaks.SetUnmanaged(this, false);
        Show();
        WindowTweaks.MakeFloating(this, clickThrough: false);
        Activate();
        return _pick.Task;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_pick is null)
        {
            return;
        }

        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
        {
            FinishPick(save: true);
        }
        else
        {
            BeginMoveDrag(e);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_pick is null)
        {
            return;
        }

        if (e.Key == Avalonia.Input.Key.Enter)
        {
            FinishPick(save: true);
        }
        else if (e.Key == Avalonia.Input.Key.Escape)
        {
            FinishPick(save: false);
        }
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
                DisplayId = _locator.Identity(screen).Id,
                X = Math.Clamp((Position.X - area.X) / (double)area.Width, 0, 1),
                Y = Math.Clamp((Position.Y - area.Y) / (double)area.Height, 0, 1),
            };
        }
        Hide();
        tcs?.TrySetResult(result);
    }
}