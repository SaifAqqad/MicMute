using Avalonia.Controls;
using Avalonia.Input;
using MicMute.App.ViewModels;

namespace MicMute.App.Settings.Dialogs;

/// <summary>The custom sounds dialog, shown over the settings window.</summary>
public partial class SoundsDialog : UserControl
{
    public SoundsDialog()
    {
        InitializeComponent();
        KeyDown += OnKeyDown;
    }

    private void Close()
    {
        if (DataContext is ProfileViewModel profile)
        {
            profile.SoundsDialogOpen = false;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    /// <summary>Clicking the dimmed backdrop closes the dialog.</summary>
    private void OnBackdropPressed(object? sender, PointerPressedEventArgs e) => Close();

    /// <summary>Clicks inside the dialog shouldn't reach the backdrop.</summary>
    private void OnSheetPressed(object? sender, PointerPressedEventArgs e) => e.Handled = true;
}