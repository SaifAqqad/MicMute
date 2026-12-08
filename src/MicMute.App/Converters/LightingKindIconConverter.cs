using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using MicMute.Core.Platform.Feedback;

namespace MicMute.App.Converters;

/// <summary>A lighting device's kind → its icon geometry.</summary>
public sealed class LightingKindIconConverter : IValueConverter
{
    public static readonly LightingKindIconConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        var key = value switch
        {
            LightingDeviceKind.Keyboard => "Icon.Keyboard",
            LightingDeviceKind.Mouse => "Icon.Mouse",
            LightingDeviceKind.Headset => "Icon.Headphones",
            LightingDeviceKind.Speaker => "Icon.Speaker",
            LightingDeviceKind.Microphone => "Icon.Mic",
            LightingDeviceKind.Monitor => "Icon.Monitor",
            LightingDeviceKind.Component => "Icon.Chip",
            _ => "Icon.Lightbulb",
        };
        return Application.Current is { } app && app.TryFindResource(key, app.ActualThemeVariant, out var icon) ? icon : null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}