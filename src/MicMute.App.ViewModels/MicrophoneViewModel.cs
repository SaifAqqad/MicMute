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

    // The constructor fills the pickers through their setters: that only shows the saved config
    // and mustn't save it again (a save re-applies the profile).
    private readonly bool _loaded;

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
        HoldAction = HoldActions.First(a => a.Value == config.HoldAction);
        _loaded = true;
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
        new(HotkeyMode.Auto, Localizer.Current.Get(StringsKeys.mic_mode_auto), Localizer.Current.Get(StringsKeys.mic_mode_auto_desc)),
        new(HotkeyMode.Separate, Localizer.Current.Get(StringsKeys.mic_mode_separate), Localizer.Current.Get(StringsKeys.mic_mode_separate_desc)),
    ];

    /// <summary>Auto mode's "When held" choices; each description spells out the whole behavior.</summary>
    public static IReadOnlyList<Choice<HoldAction>> HoldActions =>
    [
        new(Core.Config.HoldAction.Unmute, Localizer.Current.Get(StringsKeys.mic_holdAction_unmute), Localizer.Current.Get(StringsKeys.mic_holdAction_unmute_desc)),
        new(Core.Config.HoldAction.Mute, Localizer.Current.Get(StringsKeys.mic_holdAction_mute), Localizer.Current.Get(StringsKeys.mic_holdAction_mute_desc)),
    ];

    // These ignore null: the list controls clear their selection while their items are swapped, and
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

    public Choice<HoldAction> HoldAction
    {
        get;
        set
        {
            if (value is not null && SetProperty(ref field, value))
            {
                Config.HoldAction = value.Value;
                OnPropertyChanged(nameof(ReleaseDelayDescription));
                Changed();
            }
        }
    }

    public double ReleaseDelay
    {
        get => Config.ReleaseDelayMs;
        set
        {
            if (SetProperty(Config.ReleaseDelayMs, (int)Math.Round(value), Config, (c, v) => c.ReleaseDelayMs = v))
            {
                _changed();
            }
        }
    }

    /// <summary>What the delay keeps: the microphone live (holding unmutes) or muted (holding mutes).</summary>
    public string ReleaseDelayDescription => Localizer.Current.Get(Config.MutesWhileHeld ? StringsKeys.mic_releaseDelay_muted_desc : StringsKeys.mic_releaseDelay_live_desc);

    public HotkeyViewModel MuteHotkey { get; }

    public HotkeyViewModel UnmuteHotkey { get; }

    public bool IsSeparate => Mode.Value == HotkeyMode.Separate;

    public bool IsPushMode => Mode.Value is HotkeyMode.PushToTalk or HotkeyMode.PushToMute or HotkeyMode.Auto;

    public bool IsAuto => Mode.Value == HotkeyMode.Auto;

    public string MuteLabel => Mode.Value switch
    {
        HotkeyMode.Separate => Localizer.Current.Get(StringsKeys.hotkey_label_mute),
        HotkeyMode.PushToTalk => Localizer.Current.Get(StringsKeys.hotkey_label_pushToTalk),
        HotkeyMode.PushToMute => Localizer.Current.Get(StringsKeys.hotkey_label_pushToMute),
        _ => Localizer.Current.Get(StringsKeys.hotkey_label_toggle),
    };

    public string Title => SelectedDevice.DisplayName;

    private void OnSelectedDeviceChanged(DeviceOption value)
    {
        Config.Device = value.Selector;
        OnPropertyChanged(nameof(Title));
        Changed();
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
        OnPropertyChanged(nameof(IsAuto));
        OnPropertyChanged(nameof(ReleaseDelayDescription));
        Changed();
    }

    private void Changed()
    {
        if (_loaded)
        {
            _changed();
        }
    }
}