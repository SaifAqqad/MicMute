using Avalonia.Data.Converters;
using Avalonia.Media;
using MicMute.App.ViewModels;

namespace MicMute.App.Converters;

/// <summary>Visibility helpers for PermissionStatus.</summary>
public sealed class EnumEquals(PermissionStatus status) : IValueConverter
{
    public static readonly EnumEquals Ok = new(PermissionStatus.Ok);
    public static readonly EnumEquals Recommended = new(PermissionStatus.Recommended);
    public static readonly EnumEquals Required = new(PermissionStatus.Required);
    public static readonly EnumEquals Info = new(PermissionStatus.Info);

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is PermissionStatus s && s == status;

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}