using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;

namespace MicMute.App.Feedback;

/// <summary>
/// What the overlay looks like: the microphone icon (or a custom one) with an activity dot and the
/// idle-mute countdown, on a frame that only shows while unlocked. The overlay window hosts it, and the Wayland overlay renders it to a
/// bitmap, so it uses no templated controls: those only get a look once they are in a window.
/// </summary>
internal sealed class OverlayView : Border
{
    private const string MutedIcon = "M19,11C19,12.19 18.66,13.3 18.1,14.28L16.87,13.05C17.14,12.43 17.3,11.74 17.3,11H19M15,11.16L9,5.18V5A3,3 0 0,1 12,2A3,3 0 0,1 15,5V11L15,11.16M4.27,3L21,19.73L19.73,21L15.54,16.81C14.77,17.27 13.91,17.58 13,17.72V21H11V17.72C7.72,17.23 5,14.41 5,11H6.7C6.7,14 9.24,16.1 12,16.1C12.81,16.1 13.6,15.91 14.31,15.58L12.65,13.92L12,14A3,3 0 0,1 9,11V10.28L3,4.27L4.27,3Z";
    private const string LiveIcon = "M12,2A3,3 0 0,1 15,5V11A3,3 0 0,1 12,14A3,3 0 0,1 9,11V5A3,3 0 0,1 12,2M19,11C19,14.53 16.39,17.44 13,17.93V21H11V17.93C7.61,17.44 5,14.53 5,11H7A5,5 0 0,0 12,16A5,5 0 0,0 17,11H19Z";
    private static readonly Geometry MutedGeometry = Geometry.Parse(MutedIcon);
    private static readonly Geometry LiveGeometry = Geometry.Parse(LiveIcon);
    private readonly Avalonia.Controls.Shapes.Path _icon;
    private readonly Image _customIcon;
    private readonly Ellipse _dot;
    private readonly Border _countdown;
    private readonly Avalonia.Controls.Shapes.Path _countdownDigits;
    private double _countdownFontSize = 14;

    public OverlayView()
    {
        _icon = new Avalonia.Controls.Shapes.Path { Stretch = Stretch.Uniform };
        _customIcon = new Image { IsVisible = false };
        _dot = new Ellipse { Fill = new SolidColorBrush(Color.Parse("#22C55E")), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsVisible = false };
        _countdownDigits = new Avalonia.Controls.Shapes.Path { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _countdown = new Border
        {
            Child = _countdownDigits,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            // An outline, not a shadow: the Wayland overlay renders this view to a bitmap, and at
            // high DPI a shadowed border draws its content in the wrong place there.
            BorderBrush = new SolidColorBrush(Color.Parse("#59000000")),
            BorderThickness = new Thickness(1),
            IsVisible = false,
        };
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(5);
        Child = new Panel { Children = { _icon, _customIcon, _dot, _countdown } };
    }

    /// <summary>Whether the overlay shows at all: unlocked it always does, so it can be moved.</summary>
    /// <param name="counting">The idle-mute countdown runs: it shows even while the overlay is set to show only when muted.</param>
    public static bool IsShown(OverlayConfig config, MicState state, bool locked, bool userHidden, bool counting) =>
        !userHidden && (counting || !locked || config.ShowWhen == OverlayShowWhen.Always
            || (config.ShowWhen == OverlayShowWhen.Muted) == (state == MicState.Muted));

    public void Apply(OverlayConfig config, MicState state, bool locked, string? muteIcon, string? unmuteIcon)
    {
        var light = config.Theme == OverlayTheme.Light;
        var muted = state == MicState.Muted;
        _icon.Width = _icon.Height = config.Size;
        _icon.Data = muted ? MutedGeometry : LiveGeometry;
        _icon.Fill = muted ? new SolidColorBrush(Color.Parse("#E5484D")) : new SolidColorBrush(light ? Color.Parse("#1B1B1F") : Colors.White);
        // A soft halo in the opposite tone keeps the icon readable on any background: a white icon on
        // a white page, a dark one on a black game. Red reads on both, so it gets the dark halo.
        var halo = !muted && light ? Colors.White : Colors.Black;
        _icon.Effect = _customIcon.Effect = new DropShadowEffect { Color = halo, BlurRadius = 8, OffsetX = 0, OffsetY = 0, Opacity = 0.85 };
        var custom = muted ? muteIcon : unmuteIcon;
        _customIcon.IsVisible = custom is not null && File.Exists(custom);
        _icon.IsVisible = !_customIcon.IsVisible;
        if (_customIcon.IsVisible)
        {
            // Read each time: replacing a custom icon keeps its file name.
            _customIcon.Source = new Bitmap(custom!);
        }

        _customIcon.Width = _customIcon.Height = config.Size;
        _dot.Width = _dot.Height = Math.Max(6, (config.Size + 10) / 6.0);
        _countdownFontSize = Math.Max(9, Math.Round(config.Size * 0.3));
        _countdown.Height = Math.Round(_countdownFontSize * 1.5);
        _countdown.MinWidth = _countdown.Height;
        _countdown.CornerRadius = new CornerRadius(_countdown.Height / 2);
        _countdown.Padding = new Thickness(_countdown.Height / 4, 0);
        Background = locked ? Brushes.Transparent : new SolidColorBrush(light ? Color.Parse("#EFF3F3F3") : Color.Parse("#EF232323"));
    }

    public void SetActivity(bool visible) => _dot.IsVisible = visible;

    /// <summary>Seconds left before the idle mute in a badge on the bottom edge, amber and then red for the last three.</summary>
    public void SetCountdown(int? seconds)
    {
        _countdown.IsVisible = seconds is not null;
        if (seconds is not { } left)
        {
            return;
        }

        // Drawn as a path centered on the digits' ink, which sits better in a small badge than a
        // TextBlock's line box does.
        var text = new FormattedText(left.ToString(System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), _countdownFontSize, Brushes.Black);
        var ink = text.BuildGeometry(default)?.Bounds ?? default;
        _countdownDigits.Data = text.BuildGeometry(new Point(-ink.X, -ink.Y));
        _countdown.Background = left <= 3 ? CountdownUrgent : CountdownWarning;
        _countdownDigits.Fill = left <= 3 ? Brushes.White : CountdownWarningText;
    }

    private static readonly IBrush CountdownWarning = new SolidColorBrush(Color.Parse("#FFB224"));
    private static readonly IBrush CountdownWarningText = new SolidColorBrush(Color.Parse("#1B1B1F"));
    private static readonly IBrush CountdownUrgent = new SolidColorBrush(Color.Parse("#E5484D"));
}