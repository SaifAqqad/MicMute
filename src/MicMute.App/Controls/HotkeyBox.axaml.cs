using Avalonia;
using Avalonia.Controls;

namespace MicMute.App.Controls;

/// <summary>A hotkey's keycaps with Record and Remove buttons, and its options.</summary>
public partial class HotkeyBox : UserControl
{
    public static readonly StyledProperty<bool> IsCompactProperty =
        AvaloniaProperty.Register<HotkeyBox, bool>(nameof(IsCompact));

    public HotkeyBox() => InitializeComponent();

    /// <summary>
    /// Leaves out the how-to line and the "Block keys" and modifier options: the setup keeps to the
    /// keys themselves and leaves the rest to the settings.
    /// </summary>
    public bool IsCompact
    {
        get => GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }
}