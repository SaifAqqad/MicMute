using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Feedback;
using RentADeveloper.ResXLocalization;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

/// <summary>
/// The devices and zones an OpenRGB action colors: every device (including ones connected later),
/// or the ones ticked in a list read from OpenRGB.
/// </summary>
public sealed partial class OpenRgbDevicesViewModel(OpenRgbActionConfig config, ISettingsHost host, Action changed) : ObservableObject
{
    private bool _loaded;

    public ObservableCollection<OpenRgbDeviceViewModel> Devices { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowList), nameof(ShowEmpty), nameof(ShowFound), nameof(FoundSummary))]
    public partial bool IsLoading { get; set; }

    /// <summary>The last look found no OpenRGB server.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowList), nameof(ShowEmpty), nameof(ShowFound), nameof(FoundSummary))]
    public partial bool IsUnreachable { get; set; }

    public bool AllDevices
    {
        get => config.Devices is null;
        set
        {
            if (value == AllDevices)
            {
                return;
            }

            // Narrowing down starts from what's colored now: every connected device.
            config.Devices = value ? null : [.. Devices.Where(d => d.IsConnected).Select(d => new OpenRgbDeviceConfig { Name = d.Name })];
            Rebuild(Devices.Where(d => d.IsConnected).Select(d => new LightingDevice(d.Name, d.Kind, [.. d.Zones.Select(z => z.Name)])).ToList());
            OnPropertyChanged(string.Empty);
            changed();
        }
    }

    public bool ShowList => !AllDevices && Devices.Count > 0;

    public bool ShowEmpty => !IsLoading && !IsUnreachable && Devices.Count == 0;

    public bool ShowFound => AllDevices && !IsLoading && !IsUnreachable && Devices.Count > 0;

    /// <summary>Under "All devices": how many OpenRGB sees right now.</summary>
    public string FoundSummary => IsLoading || IsUnreachable ? string.Empty
        : Localizer.Current.Get(StringsKeys.actions_openRgb_found, MessageArguments.FromValues(Devices.Count(d => d.IsConnected)));

    /// <summary>The collapsed card's second line.</summary>
    public string Summary
    {
        get
        {
            if (config.Devices is not { } devices)
            {
                return Localizer.Current.Get(StringsKeys.actions_openRgb_allDevices);
            }

            if (devices.Count == 0)
            {
                return Localizer.Current.Get(StringsKeys.actions_openRgb_noneSelected);
            }

            var names = string.Join(", ", devices.Take(2).Select(d => d.Name));
            return devices.Count > 2 ? $"{names} +{devices.Count - 2}" : names;
        }
    }

    /// <summary>Reads the device list the first time the card is opened.</summary>
    public void EnsureLoaded()
    {
        if (!_loaded)
        {
            _loaded = true;
            _ = RefreshAsync();
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsLoading = true;
        IsUnreachable = false;
        var found = await host.GetLightingDevicesAsync();
        IsUnreachable = found is null;
        Rebuild(found ?? []);
        IsLoading = false;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Connected devices in OpenRGB's order, then chosen devices that aren't connected.</summary>
    private void Rebuild(IReadOnlyList<LightingDevice> found)
    {
        var saved = config.Devices ?? [];
        Devices.Clear();
        foreach (var device in found)
        {
            var entry = config.Devices is null ? new OpenRgbDeviceConfig { Name = device.Name } : saved.FirstOrDefault(s => Same(s.Name, device.Name));
            Devices.Add(new OpenRgbDeviceViewModel(device.Name, device.Kind, device.Zones, connected: true, entry, Write));
        }

        foreach (var entry in saved.Where(s => !found.Any(d => Same(d.Name, s.Name))))
        {
            Devices.Add(new OpenRgbDeviceViewModel(entry.Name, LightingDeviceKind.Other, entry.Zones ?? [], connected: false, entry, Write));
        }
    }

    private void Write()
    {
        if (!AllDevices)
        {
            config.Devices = [.. Devices.Where(d => d.IsSelected).Select(d => d.ToConfig())];
            OnPropertyChanged(nameof(Summary));
            changed();
        }
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}