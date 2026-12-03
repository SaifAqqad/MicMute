using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace MicMute.App.Controls;

/// <summary>
/// A Windows 11 Settings–style row: icon, header, description and a control on the right, with an
/// optional footer for extra content (sliders, lists).
/// </summary>
public class SettingCard : ContentControl
{
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<SettingCard, Geometry?>(nameof(Icon));

    public static readonly StyledProperty<string?> HeaderProperty = AvaloniaProperty.Register<SettingCard, string?>(nameof(Header));

    public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<SettingCard, string?>(nameof(Description));

    public static readonly StyledProperty<object?> FooterProperty = AvaloniaProperty.Register<SettingCard, object?>(nameof(Footer));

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
}
