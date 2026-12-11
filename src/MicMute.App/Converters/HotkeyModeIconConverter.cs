using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using MicMute.Core.Config;

namespace MicMute.App.Converters;

/// <summary>A hotkey mode → the icon geometry of its card in the setup.</summary>
public sealed class HotkeyModeIconConverter : IValueConverter
{
    public static readonly HotkeyModeIconConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        var key = value switch
        {
            HotkeyMode.Auto => "Icon.TapHold",
            HotkeyMode.PushToTalk => "Icon.Mic",
            HotkeyMode.PushToMute => "Icon.MicOff",
            _ => "Icon.Keyboard",
        };
        return Application.Current is { } app && app.TryFindResource(key, app.ActualThemeVariant, out var icon) ? icon : null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}