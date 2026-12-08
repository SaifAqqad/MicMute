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
/// What the overlay looks like: the microphone icon (or a custom one) with an activity dot, on a frame
/// that only shows while unlocked. The overlay window hosts it, and the Wayland overlay renders it to a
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

    public OverlayView()
    {
        _icon = new Avalonia.Controls.Shapes.Path { Stretch = Stretch.Uniform };
        _customIcon = new Image { IsVisible = false };
        _dot = new Ellipse { Fill = new SolidColorBrush(Color.Parse("#22C55E")), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsVisible = false };
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(5);
        Child = new Panel { Children = { _icon, _customIcon, _dot } };
    }

    /// <summary>Whether the overlay shows at all: unlocked it always does, so it can be moved.</summary>
    public static bool IsShown(OverlayConfig config, MicState state, bool locked, bool userHidden) =>
        !userHidden && (!locked || config.ShowWhen == OverlayShowWhen.Always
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
        Background = locked ? Brushes.Transparent : new SolidColorBrush(light ? Color.Parse("#EFF3F3F3") : Color.Parse("#EF232323"));
    }

    public void SetActivity(bool visible) => _dot.IsVisible = visible;
}