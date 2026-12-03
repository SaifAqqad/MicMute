using Avalonia.Data.Converters;
using Avalonia.Media;
using MicMute.App.ViewModels;

namespace MicMute.App.Converters;

/// <summary>"#RRGGBB" ⇄ Color for ColorPicker bindings, or "#RRGGBB" → brush for swatches.</summary>
public sealed class HexColorConverter : IValueConverter
{
    public static readonly HexColorConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        var color = value is string hex && Color.TryParse(hex, out var parsed) ? parsed : Colors.OrangeRed;
        return targetType.IsAssignableFrom(typeof(SolidColorBrush)) && targetType != typeof(object) ? new SolidColorBrush(color) : color;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value is Color c ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : "#FF572D";
}