using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MicMute.App.ViewModels;

namespace MicMute.App.Settings.Pages;

public partial class ControllersPage : UserControl
{
    public ControllersPage() => InitializeComponent();

    /// <summary>
    /// Opens the selected profile on its Hotkeys tab. The profile page keeps whichever tab was last open,
    /// so pick the first tab before showing it.
    /// </summary>
    private void OnOpenHotkeys(object? sender, RoutedEventArgs e)
    {
        if (this.FindAncestorOfType<Window>()?.FindControl<ProfilePage>("ProfilePage")?.FindControl<TabControl>("Sections") is { } sections)
        {
            sections.SelectedIndex = 0;
        }
        if (DataContext is SettingsViewModel vm)
        {
            vm.NavigateCommand.Execute(nameof(SettingsPage.Profile));
        }
    }
}