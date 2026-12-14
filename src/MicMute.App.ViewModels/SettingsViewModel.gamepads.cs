using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

/// <summary>
/// The controllers page: reading controllers on or off, the controllers connected now and the
/// ones profiles are linked to, with the profile each one switches to.
/// </summary>
public sealed partial class SettingsViewModel
{
    private IDisposable? _gamepadWatch;

    public ObservableCollection<GamepadCardViewModel> Gamepads { get; } = [];

    public bool SupportsGamepads => _host.SupportsGamepads;

    public bool IsControllersPage => Page == SettingsPage.Controllers;

    public bool GamepadsEnabled
    {
        get => _config.Hotkeys.Gamepads;
        set
        {
            Set(_config.Hotkeys.Gamepads, value, v => _config.Hotkeys.Gamepads = v);
            RefreshGamepads();
        }
    }

    /// <summary>Reading is on but nothing is connected: the page shows how to connect one.</summary>
    public bool ShowNoGamepads => GamepadsEnabled && !Gamepads.Any(g => g.IsConnected);

    public bool HasRememberedGamepads => Gamepads.Any(g => !g.IsConnected);

    private void OnGamepadsChanged()
    {
        if (IsControllersPage)
        {
            RefreshGamepads();
        }
    }

    /// <summary>Starts or stops lighting up buttons, as the controllers page shows or hides.</summary>
    private void UpdateGamepadWatch()
    {
        if (IsControllersPage && _gamepadWatch is null)
        {
            RefreshGamepads();
            _gamepadWatch = _host.WatchGamepadButtons(OnGamepadButton);
        }
        else if (!IsControllersPage && _gamepadWatch is not null)
        {
            _gamepadWatch.Dispose();
            _gamepadWatch = null;
        }
    }

    private void OnGamepadButton(int device, Key key, bool down) =>
        Gamepads.FirstOrDefault(g => g.DeviceId == device)?.OnButton(key, down);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void RefreshGamepads()
    {
        var profiles = new List<Choice<string?>> { new(null, Localizer.Current.Get(StringsKeys.gamepads_noSwitch)) };
        profiles.AddRange(_config.Profiles.Select(p => new Choice<string?>(p.Name, p.Name)));

        Gamepads.Clear();
        var connected = GamepadsEnabled ? _host.GetGamepads() : [];
        foreach (var gamepad in connected)
        {
            var matcher = new GamepadMatcher(gamepad);
            if (Gamepads.Any(g => g.IsConnected && g.Matcher.SameAs(matcher)))
            {
                continue; // a second controller of the same model links the same way
            }

            Gamepads.Add(new GamepadCardViewModel(matcher, gamepad, profiles, LinkedProfileOf(matcher), LinkGamepad));
        }

        foreach (var linked in _config.Profiles.SelectMany(p => p.LinkedGamepads))
        {
            if (!Gamepads.Any(g => g.Matcher.SameAs(linked)))
            {
                Gamepads.Add(new GamepadCardViewModel(linked, null, profiles, LinkedProfileOf(linked), LinkGamepad));
            }
        }

        OnPropertyChanged(nameof(ShowNoGamepads));
        OnPropertyChanged(nameof(HasRememberedGamepads));
    }

    private string? LinkedProfileOf(GamepadMatcher matcher) =>
        _config.Profiles.FirstOrDefault(p => p.LinkedGamepads.Any(m => m.SameAs(matcher)))?.Name;

    /// <summary>A controller links to one profile at most: picking one takes it off the others.</summary>
    private void LinkGamepad(GamepadCardViewModel card, string? profile)
    {
        foreach (var config in _config.Profiles)
        {
            config.LinkedGamepads.RemoveAll(m => m.SameAs(card.Matcher));
        }

        if (_config.FindProfile(profile) is { } target)
        {
            target.LinkedGamepads.Add(new GamepadMatcher { Name = card.Matcher.Name, Id = card.Matcher.Id });
        }

        ScheduleSave();
        if (!card.IsConnected && profile is null)
        {
            Gamepads.Remove(card); // only remembered for the link
            OnPropertyChanged(nameof(HasRememberedGamepads));
        }
    }
}