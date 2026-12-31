using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Runtime;
using MicMute.Core.Tests.Fakes;

namespace MicMute.Core.Tests.Microphones;

public class MicrophoneControllerTests
{
    private readonly FakeAudioBackend _audio = new FakeAudioBackend()
        .Add("headset", "Headset Microphone (Razer Barracuda X)")
        .Add("webcam", "Microphone (C920 HD Pro Webcam)");

    private readonly ManualDispatcher _dispatcher = new();
    private readonly List<MicStateChange> _changes = [];

    private MicrophoneController Create(HotkeyMode mode, HoldAction hold = HoldAction.Unmute, bool force = false, int? volumeLock = null, DeviceSelector? device = null, bool hotkey = true)
    {
        var config = new MicrophoneConfig
        {
            Device = device ?? DeviceSelector.Named("Headset Microphone"),
            Mode = mode,
            HoldAction = hold,
            MuteHotkey = hotkey ? new HotkeyDefinition { Keys = [Key.ShiftRight] } : null,
        };
        var target = config.Device.Kind == DeviceKind.All
            ? (IMicrophoneTarget)new AllDevicesTarget(_audio)
            : new AudioDeviceTarget(_audio, config.Device);
        var controller = new MicrophoneController(config, target, new ControllerOptions { ReleaseDelayMs = 100, ForceState = force, VolumeLock = volumeLock }, _dispatcher);
        controller.StateChanged += (_, change) => _changes.Add(change);
        controller.Enable(muteOnStartup: false);
        _changes.Clear();
        return controller;
    }

    [Fact]
    public void ToggleMutesAndUnmutesWithFeedback()
    {
        var mic = Create(HotkeyMode.Toggle);

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 0);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 50);
        Assert.True(_audio.IsMuted("headset"));
        Assert.Equal(MicState.Muted, mic.State);

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 100);
        Assert.False(_audio.IsMuted("headset"));

        Assert.Equal([new MicStateChange(MicState.Muted, true, true), new MicStateChange(MicState.Online, true, true)], _changes);
    }

    [Fact]
    public void SeparateHotkeysSetExplicitStates()
    {
        var mic = Create(HotkeyMode.Separate);

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 0);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 10);
        Assert.Equal(MicState.Muted, mic.State);
        Assert.Single(_changes); // second mute is a no-op

        mic.OnHotkey(HotkeyRole.Unmute, HotkeyEventKind.Pressed, 20);
        Assert.Equal(MicState.Online, mic.State);
    }

    [Fact]
    public void PushToTalkIsMutedUntilHeldAndHonorsTheDelay()
    {
        var mic = Create(HotkeyMode.PushToTalk);
        Assert.True(_audio.IsMuted("headset")); // idle state applied on enable

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 0);
        Assert.False(_audio.IsMuted("headset"));

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 500);
        _dispatcher.Advance(99);
        Assert.False(_audio.IsMuted("headset"));
        _dispatcher.Advance(1);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void PressingAgainDuringTheDelayKeepsTheMicOpen()
    {
        var mic = Create(HotkeyMode.PushToTalk);

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 0);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 300);
        _dispatcher.Advance(50);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 350);
        _dispatcher.Advance(500);

        Assert.False(_audio.IsMuted("headset"));
    }

    [Fact]
    public void PushToMuteIsTheInverse()
    {
        var mic = Create(HotkeyMode.PushToMute);
        Assert.False(_audio.IsMuted("headset"));

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 0);
        Assert.True(_audio.IsMuted("headset"));
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 400);
        _dispatcher.Advance(100);
        Assert.False(_audio.IsMuted("headset"));
    }

    [Fact]
    public void AutoShortPressToggles()
    {
        var mic = Create(HotkeyMode.Auto);

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 1000);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 1150); // < 200 ms
        _dispatcher.Advance(1000);
        Assert.Equal(MicState.Online, mic.State);

        // Another press while live mutes immediately (toggle back to idle).
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 3000);
        Assert.Equal(MicState.Muted, mic.State);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 3600);
        _dispatcher.Advance(1000);
        Assert.Equal(MicState.Muted, mic.State);
    }

    [Fact]
    public void AutoLongPressActsAsPushToTalk()
    {
        var mic = Create(HotkeyMode.Auto);

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 1000);
        Assert.Equal(MicState.Online, mic.State);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 1600);
        _dispatcher.Advance(100);
        Assert.Equal(MicState.Muted, mic.State);
    }

    [Fact]
    public void AutoWithoutAHotkeyKeepsTheCurrentStateUntilOneIsSet()
    {
        var mic = Create(HotkeyMode.Auto, hotkey: false);

        Assert.False(_audio.IsMuted("headset"));
        Assert.Equal(MicState.Online, mic.State);
    }

    [Fact]
    public void AutoHoldingToMuteStartsLiveAndMutesOnlyWhileHeld()
    {
        var mic = Create(HotkeyMode.Auto, HoldAction.Mute);
        Assert.False(_audio.IsMuted("headset"));

        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 1000);
        Assert.Equal(MicState.Muted, mic.State);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 1600);
        _dispatcher.Advance(100);
        Assert.Equal(MicState.Online, mic.State);

        // A tap mutes and stays muted.
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 3000);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 3100);
        _dispatcher.Advance(1000);
        Assert.Equal(MicState.Muted, mic.State);
    }

    [Fact]
    public void ExternalChangesAreAdoptedWithoutFeedback()
    {
        var mic = Create(HotkeyMode.Toggle);

        _audio.External("headset", muted: true);

        Assert.Equal(MicState.Muted, mic.State);
        Assert.Equal([new MicStateChange(MicState.Muted, false, false)], _changes);
    }

    [Fact]
    public void ForceStateRevertsExternalChanges()
    {
        var mic = Create(HotkeyMode.Toggle, force: true);

        _audio.External("headset", muted: true);

        Assert.False(_audio.IsMuted("headset"));
        Assert.Equal(MicState.Online, mic.State);
        Assert.Empty(_changes);
    }

    [Fact]
    public void ExternalChangesAreAdoptedWhenNotForced()
    {
        var mic = Create(HotkeyMode.Toggle);

        _audio.External("headset", muted: true);

        Assert.Equal(MicState.Muted, mic.State);
        Assert.Single(_changes);
    }

    [Fact]
    public void LateEchoOfOurOwnChangeIsIgnored()
    {
        var mic = Create(HotkeyMode.PushToTalk, device: DeviceSelector.All);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 0);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Released, 500);
        _dispatcher.Advance(100);
        Assert.Equal(MicState.Muted, mic.State);

        _audio.StaleEvent("webcam", muted: false); // the press's unmute, delivered after the release

        Assert.Equal(MicState.Muted, mic.State);
        Assert.True(_audio.IsMuted("headset"));
        Assert.True(_audio.IsMuted("webcam"));
    }

    [Fact]
    public void VolumeLockReappliesTheLockedVolume()
    {
        Create(HotkeyMode.Toggle, volumeLock: 80);
        Assert.Equal(80, _audio.Volume("headset"));

        _audio.External("headset", volume: 35);

        Assert.Equal(80, _audio.Volume("headset"));
    }

    [Fact]
    public void UnpluggedDeviceBecomesUnavailableAndRecovers()
    {
        var mic = Create(HotkeyMode.Toggle);

        _audio.Remove("headset");
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 0);
        Assert.Equal(MicState.Unavailable, mic.State);

        _audio.Plug("headset2", "Headset Microphone (Razer Barracuda X)", muted: false);
        mic.OnHotkey(HotkeyRole.Mute, HotkeyEventKind.Pressed, 100);
        Assert.Equal(MicState.Muted, mic.State);
        Assert.True(_audio.IsMuted("headset2"));
    }

    [Fact]
    public void AllMicrophonesMutesEveryDeviceIncludingNewOnes()
    {
        var mic = Create(HotkeyMode.Toggle, device: DeviceSelector.All);

        mic.Toggle();
        Assert.True(_audio.IsMuted("headset"));
        Assert.True(_audio.IsMuted("webcam"));

        _audio.Plug("usb", "USB Mic");
        Assert.True(_audio.IsMuted("usb"));
        Assert.Equal("Microphones", mic.ShortName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyMutedGroupMutesNewMicrophonesBeforeAnyHotkeyPress(bool pluggedMuted)
    {
        _audio.External("headset", muted: true);
        _audio.External("webcam", muted: true);
        using var mic = Create(HotkeyMode.Toggle, device: DeviceSelector.All);

        _audio.Plug("usb", "USB Mic", muted: pluggedMuted);

        Assert.True(_audio.IsMuted("headset"));
        Assert.True(_audio.IsMuted("webcam"));
        Assert.True(_audio.IsMuted("usb"));
        Assert.Equal(MicState.Muted, mic.State);
    }

    [Fact]
    public void AllMicrophonesKeepsTheFirstDevicesStateWhenNoneWereAvailableAtStartup()
    {
        _audio.Remove("headset");
        _audio.Remove("webcam");
        using var mic = Create(HotkeyMode.Toggle, device: DeviceSelector.All);

        _audio.Plug("usb", "USB Mic", muted: true);
        _audio.Plug("other", "Another Mic");

        Assert.True(_audio.IsMuted("usb"));
        Assert.True(_audio.IsMuted("other"));
        Assert.Equal(MicState.Muted, mic.State);
    }

    [Fact]
    public void DefaultTargetFollowsTheSystemDefault()
    {
        var mic = Create(HotkeyMode.Toggle, device: DeviceSelector.Default);
        _audio.DefaultId = "webcam";

        mic.Toggle();

        Assert.True(_audio.IsMuted("webcam"));
        Assert.False(_audio.IsMuted("headset"));
    }

    [Fact]
    public void StateTextShortensLongNamesLikeV1()
    {
        var mic = Create(HotkeyMode.Toggle, device: DeviceSelector.Named("Microphone (C920"));
        Assert.Equal("Microphone Online", mic.StateText);

        var headset = Create(HotkeyMode.Toggle);
        Assert.Equal("Headset Micr… Online", headset.StateText);
    }

    [Theory]
    [InlineData("Headset Microphone (Razer Barracuda X)", "razer")]
    [InlineData("headset microphone (razer barracuda x)", "razer")]
    [InlineData("Webcam", "webcam")]
    [InlineData("Mic (Razer Barracuda X)", "linux-razer")] // Windows name used on Linux
    public void DeviceMatcherUsesV1RulesAndProductFallback(string configured, string expectedId)
    {
        var devices = new List<AudioDevice>
        {
            new("razer", "Headset Microphone (Razer Barracuda X)", false),
            new("webcam", "Microphone (C920 HD Pro Webcam)", false),
        };
        if (expectedId == "linux-razer")
        {
            devices = [new("linux-razer", "Razer Barracuda X Mono", false)];
        }

        Assert.Equal(expectedId, DeviceMatcher.Find(devices, DeviceSelector.Named(configured))?.Id);
    }
}