using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;
using MicMute.App.ViewModels;
using System.Collections;
using System.Windows.Input;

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
        {
            value = match;
        }

        AddCommand?.Execute(value);
        Input.Text = string.Empty;
        Input.SelectedItem = null;
    }
}