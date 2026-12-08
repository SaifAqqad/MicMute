using CommunityToolkit.Mvvm.ComponentModel;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Feedback;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.ViewModels;

/// <summary>
/// A row in the OpenRGB device picker: a device OpenRGB sees, or one the action names that isn't
/// connected right now (kept, so it lights up again when it's back).
/// </summary>
public sealed class OpenRgbDeviceViewModel : ObservableObject
{
    private readonly Action _changed;

    /// <summary>The saved zones of a device that isn't connected, kept as they were.</summary>
    private readonly List<string>? _savedZones;
    private bool _isSelected;

    /// <param name="saved">What the action stores for this device, or null when it isn't chosen.</param>
    public OpenRgbDeviceViewModel(string name, LightingDeviceKind kind, IReadOnlyList<string> zones, bool connected, OpenRgbDeviceConfig? saved, Action changed)
    {
        Name = name;
        Kind = kind;
        IsConnected = connected;
        _changed = changed;
        _isSelected = saved is not null;
        _savedZones = connected ? null : saved?.Zones;

        // No saved zones means the whole device, so every chip starts on.
        var chosen = saved?.Zones is { Count: > 0 } savedZones ? savedZones : null;
        Zones = [.. zones.Select(z => new OpenRgbZoneViewModel(z, chosen is null || chosen.Contains(z, StringComparer.OrdinalIgnoreCase), OnZoneToggled))];
    }

    public string Name { get; }

    public LightingDeviceKind Kind { get; }

    public bool IsConnected { get; }

    public IReadOnlyList<OpenRgbZoneViewModel> Zones { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                // Choosing a device again starts from the whole device.
                if (value && Zones.All(z => !z.IsSelected))
                {
                    foreach (var zone in Zones)
                    {
                        zone.Reset(true);
                    }
                }

                Refresh();
                _changed();
            }
        }
    }

    /// <summary>Zone chips are worth showing only when there's more than one zone to pick from.</summary>
    public bool ShowZones => IsSelected && IsConnected && Zones.Count > 1;

    /// <summary>"Not connected", "2 of 3 zones", "3 zones", or nothing for a single-zone device.</summary>
    public string Detail
    {
        get
        {
            if (!IsConnected)
            {
                return Localizer.Current.Get(StringsKeys.actions_openRgb_notConnected);
            }

            if (Zones.Count < 2)
            {
                return string.Empty;
            }

            var selected = Zones.Count(z => z.IsSelected);
            return IsSelected && selected < Zones.Count
                ? Localizer.Current.Get(StringsKeys.actions_openRgb_someZones, MessageArguments.FromValues(selected, Zones.Count))
                : Localizer.Current.Get(StringsKeys.actions_openRgb_zones, MessageArguments.FromValues(Zones.Count));
        }
    }

    /// <summary>What the action stores; all zones chosen is the whole device, so zones added later count too.</summary>
    public OpenRgbDeviceConfig ToConfig() => new()
    {
        Name = Name,
        Zones = !IsConnected ? _savedZones
            : Zones.All(z => z.IsSelected) ? null
            : [.. Zones.Where(z => z.IsSelected).Select(z => z.Name)],
    };

    private void OnZoneToggled()
    {
        // Turning off the last zone turns off the device.
        if (Zones.All(z => !z.IsSelected))
        {
            IsSelected = false;
            return;
        }

        Refresh();
        _changed();
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(ShowZones));
        OnPropertyChanged(nameof(Detail));
    }
}