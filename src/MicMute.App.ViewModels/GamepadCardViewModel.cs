using CommunityToolkit.Mvvm.ComponentModel;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;
using System.Collections.ObjectModel;
using System.Globalization;

namespace MicMute.App.ViewModels;

/// <summary>
/// A controller on the controllers page: connected (its buttons light up as they're pressed), or
/// remembered because a profile is linked to it.
/// </summary>
public sealed partial class GamepadCardViewModel : ObservableObject
{
    private readonly Action<GamepadCardViewModel, string?> _link;
    private readonly HashSet<Key> _pressed = [];
    private bool _loading;

    public GamepadCardViewModel(GamepadMatcher matcher, GamepadInfo? connected, IReadOnlyList<Choice<string?>> profiles, string? linkedProfile, Action<GamepadCardViewModel, string?> link)
    {
        _link = link;
        Matcher = matcher;
        DeviceId = connected?.Id;
        Layout = connected?.Layout ?? LayoutFromId(matcher.Id);
        Profiles = profiles;
        _loading = true;
        LinkedProfile = profiles.FirstOrDefault(p => p.Value == linkedProfile) ?? profiles[0];
        _loading = false;
    }

    public GamepadMatcher Matcher { get; }

    /// <summary>The connection's ID in input events; null while it isn't connected.</summary>
    public int? DeviceId { get; }

    public bool IsConnected => DeviceId is not null;

    public string Name => Matcher.Name;

    public string? HardwareId => Matcher.Id;

    public GamepadLayout Layout { get; }

    public string LayoutName => GamepadLabels.LayoutName(Layout);

    /// <summary>"Don't switch" first, then every profile.</summary>
    public IReadOnlyList<Choice<string?>> Profiles { get; }

    [ObservableProperty]
    public partial Choice<string?> LinkedProfile { get; set; }

    /// <summary>The buttons held now, in the order a hotkey would show them.</summary>
    public ObservableCollection<Keycap> Pressed { get; } = [];

    /// <summary>A fresh set on every change, so the drawing notices.</summary>
    [ObservableProperty]
    public partial IReadOnlyCollection<Key> PressedKeys { get; set; } = [];

    public bool HasPressed => Pressed.Count > 0;

    partial void OnLinkedProfileChanged(Choice<string?> value)
    {
        if (!_loading && value is not null)
        {
            _link(this, value.Value);
        }
    }

    public void OnButton(Key key, bool down)
    {
        if (down ? !_pressed.Add(key) : !_pressed.Remove(key))
        {
            return;
        }

        PressedKeys = [.. _pressed];
        Pressed.Clear();
        foreach (var held in _pressed.OrderBy(KeyInfo.GamepadOrder).ThenBy(k => k))
        {
            Pressed.Add(Keycap.For(held, Layout, KeyDisplayStyle.Default));
        }

        OnPropertyChanged(nameof(HasPressed));
    }

    /// <summary>A remembered controller's brand, from the vendor half of "054c:0ce6".</summary>
    private static GamepadLayout LayoutFromId(string? id) =>
        id?.Split(':')[0] is { Length: > 0 } vendor && int.TryParse(vendor, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value)
            ? GamepadMaps.LayoutFor(value)
            : GamepadLayout.Generic;
}