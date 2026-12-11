using Avalonia;
using Avalonia.Controls;
using System.Windows.Input;

namespace MicMute.App.Controls;

/// <summary>
/// One permission or integration: its state, what it's for and the buttons that fix it. The
/// commands get the row's <see cref="ViewModels.PermissionItem"/>.
/// </summary>
public partial class PermissionRow : UserControl
{
    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<PermissionRow, ICommand?>(nameof(Command));

    public static readonly StyledProperty<ICommand?> SecondaryCommandProperty =
        AvaloniaProperty.Register<PermissionRow, ICommand?>(nameof(SecondaryCommand));

    public PermissionRow() => InitializeComponent();

    /// <summary>Runs the main action.</summary>
    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    /// <summary>Runs the second, less prominent action.</summary>
    public ICommand? SecondaryCommand
    {
        get => GetValue(SecondaryCommandProperty);
        set => SetValue(SecondaryCommandProperty, value);
    }
}