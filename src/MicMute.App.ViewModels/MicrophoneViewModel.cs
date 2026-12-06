using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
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
            Devices.Add(new DeviceOption(config.Device, Localizer.Current.Get(StringsKeys.mic_notConnected, MessageArguments.FromValues(config.Device.DisplayName))));
        }

        SelectedDevice = Devices.First(d => d.Selector.Equals(config.Device));
        Mode = Modes.First(m => m.Value == config.Mode);
        MuteHotkey = new HotkeyViewModel(host, MuteLabel, config.MuteHotkey, hk => { Config.MuteHotkey = hk; _changed(); });
        UnmuteHotkey = new HotkeyViewModel(host, Localizer.Current.Get(StringsKeys.hotkey_label_unmute), config.UnmuteHotkey, hk => { Config.UnmuteHotkey = hk; _changed(); });
    }

    public MicrophoneConfig Config { get; }

    public IRelayCommand Remove { get; }

    public ObservableCollection<DeviceOption> Devices { get; }

    public static IReadOnlyList<Choice<HotkeyMode>> Modes =>
    [
        new(HotkeyMode.Toggle, Localizer.Current.Get(StringsKeys.mic_mode_toggle), Localizer.Current.Get(StringsKeys.mic_mode_toggle_desc)),
        new(HotkeyMode.PushToTalk, Localizer.Current.Get(StringsKeys.mic_mode_pushToTalk), Localizer.Current.Get(StringsKeys.mic_mode_pushToTalk_desc)),
        new(HotkeyMode.PushToMute, Localizer.Current.Get(StringsKeys.mic_mode_pushToMute), Localizer.Current.Get(StringsKeys.mic_mode_pushToMute_desc)),
        new(HotkeyMode.Separate, Localizer.Current.Get(StringsKeys.mic_mode_separate), Localizer.Current.Get(StringsKeys.mic_mode_separate_desc)),
    ];

    // Both ignore null: the list controls clear their selection while their items are swapped, and
    // Title / IsSeparate read these without null checks.
    public DeviceOption SelectedDevice
    {
        get;
        set
        {
            if (value is not null && SetProperty(ref field, value))
            {
                OnSelectedDeviceChanged(value);
            }
        }
    }

    public Choice<HotkeyMode> Mode
    {
        get;
        set
        {
            if (value is not null && SetProperty(ref field, value))
            {
                OnModeChanged(value);
            }
        }
    }

    public HotkeyViewModel MuteHotkey { get; }

    public HotkeyViewModel UnmuteHotkey { get; }

    public bool IsSeparate => Mode.Value == HotkeyMode.Separate;

    public bool IsPushMode => Mode.Value is HotkeyMode.PushToTalk or HotkeyMode.PushToMute;

    public string MuteLabel => Mode.Value switch
    {
        HotkeyMode.Separate => Localizer.Current.Get(StringsKeys.hotkey_label_mute),
        HotkeyMode.PushToTalk => Localizer.Current.Get(StringsKeys.hotkey_label_pushToTalk),
        HotkeyMode.PushToMute => Localizer.Current.Get(StringsKeys.hotkey_label_pushToMute),
        _ => Localizer.Current.Get(StringsKeys.hotkey_label_toggle),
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

    public string HybridDescription => Localizer.Current.Get(Mode.Value == HotkeyMode.PushToMute ? StringsKeys.mic_tapToToggle_pushToMute : StringsKeys.mic_tapToToggle_pushToTalk);

    private void OnSelectedDeviceChanged(DeviceOption value)
    {
        Config.Device = value.Selector;
        OnPropertyChanged(nameof(Title));
        _changed();
    }

    private void OnModeChanged(Choice<HotkeyMode> value)
    {
        Config.Mode = value.Value;
        if (value.Value != HotkeyMode.Separate)
        {
            Config.UnmuteHotkey = null;
        }

        // Null while the constructor sets the first mode.
        if (MuteHotkey is not null)
        {
            MuteHotkey.Label = MuteLabel;
        }

        OnPropertyChanged(nameof(IsSeparate));
        OnPropertyChanged(nameof(IsPushMode));
        OnPropertyChanged(nameof(MuteLabel));
        OnPropertyChanged(nameof(HybridDescription));
        _changed();
    }
}