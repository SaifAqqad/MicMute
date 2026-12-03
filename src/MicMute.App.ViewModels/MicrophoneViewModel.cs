using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

/// <summary>One microphone of a profile: device, hotkey mode and hotkeys.</summary>
public sealed partial class MicrophoneViewModel : ObservableObject
{
    private readonly ISettingsHost _host;
    private readonly Action _changed;

    public MicrophoneViewModel(ISettingsHost host, MicrophoneConfig config, IReadOnlyList<DeviceOption> devices, Action changed, Action<MicrophoneViewModel> remove)
    {
        _host = host;
        Config = config;
        _changed = changed;
        Remove = new RelayCommand(() => remove(this));
        Devices = new ObservableCollection<DeviceOption>(devices);
        if (!Devices.Any(d => d.Selector.Equals(config.Device)))
        {
            Devices.Add(new DeviceOption(config.Device, config.Device.DisplayName + " (not connected)"));
        }

        SelectedDevice = Devices.First(d => d.Selector.Equals(config.Device));
        Mode = Modes.First(m => m.Value == config.Mode);
        MuteHotkey = new HotkeyViewModel(host, MuteLabel, config.MuteHotkey, hk => { Config.MuteHotkey = hk; _changed(); });
        UnmuteHotkey = new HotkeyViewModel(host, "Unmute hotkey", config.UnmuteHotkey, hk => { Config.UnmuteHotkey = hk; _changed(); });
    }

    public MicrophoneConfig Config { get; }

    public IRelayCommand Remove { get; }

    public ObservableCollection<DeviceOption> Devices { get; }

    public static IReadOnlyList<Choice<HotkeyMode>> Modes { get; } =
    [
        new(HotkeyMode.Toggle, "Toggle", "One hotkey mutes and unmutes"),
        new(HotkeyMode.PushToTalk, "Push to talk", "Unmuted while the hotkey is held"),
        new(HotkeyMode.PushToMute, "Push to mute", "Muted while the hotkey is held"),
        new(HotkeyMode.Separate, "Separate", "Different hotkeys to mute and unmute"),
    ];

    [ObservableProperty]
    public partial DeviceOption SelectedDevice { get; set; }

    [ObservableProperty]
    public partial Choice<HotkeyMode> Mode { get; set; }

    public HotkeyViewModel MuteHotkey { get; }

    public HotkeyViewModel UnmuteHotkey { get; }

    public bool IsSeparate => Mode.Value == HotkeyMode.Separate;

    public bool IsPushMode => Mode.Value is HotkeyMode.PushToTalk or HotkeyMode.PushToMute;

    public string MuteLabel => Mode.Value switch
    {
        HotkeyMode.Separate => "Mute hotkey",
        HotkeyMode.PushToTalk => "Push-to-talk hotkey",
        HotkeyMode.PushToMute => "Push-to-mute hotkey",
        _ => "Toggle hotkey",
    };

    public bool Hybrid
    {
        get => Config.Hybrid;
        set
        {
            if (SetProperty(Config.Hybrid, value, Config, (c, v) => c.Hybrid = v))
            {
                _changed();
            }
        }
    }

    public string Title => SelectedDevice.DisplayName;

    partial void OnSelectedDeviceChanged(DeviceOption value)
    {
        if (value is null)
            return;
        Config.Device = value.Selector;
        OnPropertyChanged(nameof(Title));
        _changed();
    }

    partial void OnModeChanged(Choice<HotkeyMode> value)
    {
        if (value is null)
            return;
        Config.Mode = value.Value;
        if (value.Value != HotkeyMode.Separate)
            Config.UnmuteHotkey = null;
        if (MuteHotkey is not null)
            MuteHotkey.Label = MuteLabel;
        OnPropertyChanged(nameof(IsSeparate));
        OnPropertyChanged(nameof(IsPushMode));
        OnPropertyChanged(nameof(MuteLabel));
        _changed();
    }
}