using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;
using MicMute.App.ViewModels;

namespace MicMute.App.Controls;

/// <summary>Chips for app names with an autocomplete box of running apps.</summary>
public partial class AppList : UserControl
{
    public static readonly StyledProperty<IEnumerable?> AppsProperty = AvaloniaProperty.Register<AppList, IEnumerable?>(nameof(Apps));

    public static readonly StyledProperty<IEnumerable?> SuggestionsProperty = AvaloniaProperty.Register<AppList, IEnumerable?>(nameof(Suggestions));

    public static readonly StyledProperty<ICommand?> AddCommandProperty = AvaloniaProperty.Register<AppList, ICommand?>(nameof(AddCommand));

    public static readonly StyledProperty<ICommand?> RemoveCommandProperty = AvaloniaProperty.Register<AppList, ICommand?>(nameof(RemoveCommand));

    public AppList() => InitializeComponent();

    public IEnumerable? Apps { get => GetValue(AppsProperty); set => SetValue(AppsProperty, value); }

    public IEnumerable? Suggestions { get => GetValue(SuggestionsProperty); set => SetValue(SuggestionsProperty, value); }

    public ICommand? AddCommand { get => GetValue(AddCommandProperty); set => SetValue(AddCommandProperty, value); }

    public ICommand? RemoveCommand { get => GetValue(RemoveCommandProperty); set => SetValue(RemoveCommandProperty, value); }

    private void OnAdd(object? sender, RoutedEventArgs e)
    {
        object? value = Input.SelectedItem as AppOption ?? (object?)Input.Text;
        if (value is string text && Suggestions?.OfType<AppOption>().FirstOrDefault(a => a.DisplayName == text) is { } match)
            value = match;
        AddCommand?.Execute(value);
        Input.Text = string.Empty;
        Input.SelectedItem = null;
    }
}

/// <summary>"#RRGGBB" ⇄ Color for ColorPicker bindings.</summary>
public sealed class HexColorConverter : IValueConverter
{
    public static readonly HexColorConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value is string hex && Color.TryParse(hex, out var color) ? color : Colors.OrangeRed;

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value is Color c ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : "#FF572D";
}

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
