using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace MicMute.App.Converters;

/// <summary>Image file path → bitmap, or null when the file is missing or unreadable.</summary>
public sealed class ImageFileConverter : IValueConverter
{
    public static readonly ImageFileConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        if (value is not string path || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return new Bitmap(path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}