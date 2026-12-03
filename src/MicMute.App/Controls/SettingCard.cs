using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace MicMute.App.Controls;

/// <summary>
/// A settings row: icon, header, description and a control on the right, with an optional footer
/// for extra content (sliders, lists). A row whose control is a toggle switch flips it when clicked
/// anywhere, not just on the switch.
/// </summary>
public class SettingCard : ContentControl
{
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<SettingCard, Geometry?>(nameof(Icon));

    public static readonly StyledProperty<string?> HeaderProperty = AvaloniaProperty.Register<SettingCard, string?>(nameof(Header));

    public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<SettingCard, string?>(nameof(Description));

    public static readonly StyledProperty<object?> FooterProperty = AvaloniaProperty.Register<SettingCard, object?>(nameof(Footer));

    public SettingCard() => Tapped += OnTapped;

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public object? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty)
        {
            PseudoClasses.Set(":toggle", change.NewValue is ToggleSwitch);
        }
    }

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (e.Handled || Content is not ToggleSwitch { IsEffectivelyEnabled: true } toggle)
        {
            return;
        }

        // Clicks on the switch itself or on other controls (e.g. in the footer) are theirs.
        for (var visual = e.Source as Visual; visual is not null && visual != this; visual = visual.GetVisualParent())
        {
            if (visual is InputElement { Focusable: true })
            {
                return;
            }
        }

        // SetCurrentValue keeps the two-way binding, so the change reaches the view model.
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, toggle.IsChecked != true);
        e.Handled = true;
    }
}