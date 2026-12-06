using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace MicMute.App.Settings.Pages;

public partial class ProfilePage : UserControl
{
    public ProfilePage() => InitializeComponent();

    /// <summary>
    /// The view model refuses an empty profile name or idle time and keeps the old one, but the box would
    /// stay blank. Once the binding has written its value, read the setting back into the box.
    /// </summary>
    private void OnEditLostFocus(object? sender, RoutedEventArgs e)
    {
        AvaloniaProperty? property = sender switch
        {
            NumericUpDown => NumericUpDown.ValueProperty,
            TextBox => TextBox.TextProperty,
            _ => null,
        };
        if (sender is AvaloniaObject box && property is not null)
        {
            Dispatcher.UIThread.Post(() => BindingOperations.GetBindingExpressionBase(box, property)?.UpdateTarget());
        }
    }
}