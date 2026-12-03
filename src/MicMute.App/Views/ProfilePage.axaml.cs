using Avalonia.Controls;
using Avalonia.Interactivity;

namespace MicMute.App.Views;

public partial class ProfilePage : UserControl
{
    public ProfilePage() => InitializeComponent();

    private void OnCloseMoveWarning(object? sender, RoutedEventArgs e) => MoveSystemOsd.Flyout?.Hide();
}