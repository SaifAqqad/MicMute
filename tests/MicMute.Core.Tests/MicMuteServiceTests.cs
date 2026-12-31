using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Input;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Runtime;
using MicMute.Core.Tests.Fakes;

namespace MicMute.Core.Tests;

public sealed class MicMuteServiceTests : IDisposable
{
    private readonly FakeAudioBackend _audio = new FakeAudioBackend()
        .Add("headset", "Headset Microphone (Razer Barracuda X)")
        .Add("webcam", "Microphone (C920 HD Pro Webcam)");

    private readonly ManualDispatcher _dispatcher = new();
    private readonly FakeInput _input = new();
    private readonly FakeTray _tray = new();
    private readonly FakeOsd _osd = new();
    private readonly FakeSound _sound = new();
    private readonly FakeWindows _windows = new();
    private readonly FakeIdle _idle = new();
    private readonly FakeShell _shell = new();
    private readonly FakeOverlay _overlay = new();
    private readonly FakeLighting _lighting = new("OpenRGB");
    private readonly FakeGamepads _gamepads = new();
    private MicMuteService? _service;

    public void Dispose() => _service?.Dispose();

    private static HotkeyDefinition Hk(string ahk) => AhkHotkeyParser.Parse(ahk);

    private static ProfileConfig Profile(string name, params MicrophoneConfig[] mics)
    {
        var profile = new ProfileConfig { Name = name, Microphones = [.. mics] };
        profile.Sound.Enabled = true;
        profile.Osd.Enabled = true;
        return profile;
    }

    private static MicrophoneConfig Mic(string device, string hotkey, HotkeyMode mode = HotkeyMode.Toggle) =>
        new() { Device = DeviceSelector.Named(device), MuteHotkey = Hk(hotkey), Mode = mode };

    private MicMuteService Start(AppConfig config, string? profile = null)
    {
        config.Normalize();
        var platform = new PlatformServices
        {
            Name = "Fake", Audio = _audio, Input = _input, Tray = _tray, Osd = _osd, Sound = _sound, Windows = _windows, Idle = _idle,
            Overlay = _overlay, Gamepads = _gamepads,
        };
        platform.Lighting.Add(_lighting);
        _service = new MicMuteService(platform, _dispatcher, new HotkeyEngine(), config) { Shell = _shell };
        _service.Start(profile);
        return _service;
    }

    [Fact]
    public void HotkeyTogglesWithSoundOsdAndTray()
    {
        Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] });

        _input.Press(Key.ControlLeft, Key.KeyM);

        Assert.True(_audio.IsMuted("headset"));
        Assert.Equal([SoundKind.Mute], _sound.Played);
        Assert.Equal("Microphone Muted", Assert.Single(_osd.Shown).Text);
        Assert.Equal(OsdAccent.Muted, _osd.Shown[0].Accent);
        Assert.Equal(MicState.Muted, _tray.Last!.State);
        Assert.Equal("Microphone Muted", _tray.Last.Tooltip);
    }

    [Fact]
    public void SharedHotkeyGivesFeedbackOnceAndForcesState()
    {
        var service = Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"), Mic("Webcam", "^M"))] });

        _input.Press(Key.ControlLeft, Key.KeyM);

        Assert.True(_audio.IsMuted("headset"));
        Assert.True(_audio.IsMuted("webcam"));
        Assert.Single(_sound.Played);
        Assert.Equal("Microphone Muted", Assert.Single(_osd.Shown).Text); // generic text for a shared hotkey
        Assert.All(service.Controllers, c => Assert.True(c.Options.ForceState));
        Assert.Null(_tray.Last!.State); // static icon with several microphones
    }

    [Fact]
    public void SeparateMicrophoneHotkeysNameTheMicrophone()
    {
        Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"), Mic("Webcam", "^W"))] });

        _input.Press(Key.ControlLeft, Key.KeyM);

        Assert.Equal("Headset Micr… Muted", Assert.Single(_osd.Shown).Text);
    }

    [Fact]
    public void SeveralEntriesForAllMicrophonesEachKeepTheirHotkey()
    {
        MicrophoneConfig All(HotkeyDefinition hotkey) => new() { Device = DeviceSelector.All, Mode = HotkeyMode.Auto, MuteHotkey = hotkey };
        var chord = new HotkeyDefinition { Keys = [Key.GamepadLeftTrigger, Key.GamepadStart], Passthrough = true };
        var service = Start(new AppConfig
        {
            ForceMicrophoneState = true,
            Profiles = [Profile("Default", All(chord), All(Hk("p")), Mic("Webcam", "^W"))],
        });
        Assert.Single(service.Controllers); // one microphone, two hotkeys; "All" still replaces the webcam
        Assert.True(_audio.IsMuted("headset"));

        _input.Press(Key.KeyP);
        Assert.False(_audio.IsMuted("headset"));
        Assert.False(_audio.IsMuted("webcam"));

        var pad = _gamepads.Connect("GameSir", "3537:1093");
        pad.Set(Key.GamepadLeftTrigger, true);
        pad.Set(Key.GamepadStart, true);
        pad.Set(Key.GamepadStart, false);
        pad.Set(Key.GamepadLeftTrigger, false);
        Assert.True(_audio.IsMuted("headset"));
        Assert.True(_audio.IsMuted("webcam"));
        Assert.Equal(MicState.Muted, _tray.Last!.State); // still a single microphone to the tray
    }

    [Fact]
    public void EachHotkeyOfAMicrophoneUsesItsOwnMode()
    {
        var profile = Profile("Default", Mic("Headset", "^M"), Mic("Headset", "F13", HotkeyMode.PushToTalk));
        var service = Start(new AppConfig { Profiles = [profile] });
        Assert.Single(service.Controllers);

        _input.Press(Key.ControlLeft, Key.KeyM);
        Assert.True(_audio.IsMuted("headset"));

        _input.Down(Key.F13);
        Assert.False(_audio.IsMuted("headset"));
        _input.Up(Key.F13);
        _dispatcher.Advance(100);
        Assert.True(_audio.IsMuted("headset"));

        Assert.Equal([SoundKind.Mute, SoundKind.PttOn, SoundKind.PttOff], _sound.Played);
        Assert.Equal("Microphone Muted", _osd.Shown[^1].Text); // one microphone: not named
    }

    [Theory]
    [InlineData(HotkeyMode.PushToTalk, Key.F13, Key.F14)]
    [InlineData(HotkeyMode.PushToTalk, Key.F14, Key.F13)]
    [InlineData(HotkeyMode.PushToMute, Key.F13, Key.F14)]
    [InlineData(HotkeyMode.PushToMute, Key.F14, Key.F13)]
    public void PushHotkeysKeepTheMicrophoneHeldUntilTheLastKeyIsReleased(HotkeyMode mode, Key firstUp, Key lastUp)
    {
        var profile = Profile("Default", Mic("Headset", "F13", mode), Mic("Headset", "F14", mode));
        Start(new AppConfig { Profiles = [profile] });
        var mutedWhileHeld = mode == HotkeyMode.PushToMute;

        _input.Down(Key.F13);
        _input.Down(Key.F14);
        _input.Up(firstUp);
        _dispatcher.Advance(100);
        Assert.Equal(mutedWhileHeld, _audio.IsMuted("headset"));

        _input.Up(lastUp);
        _dispatcher.Advance(99);
        Assert.Equal(mutedWhileHeld, _audio.IsMuted("headset"));
        _dispatcher.Advance(1);
        Assert.Equal(!mutedWhileHeld, _audio.IsMuted("headset"));
        Assert.Equal(2, _sound.Played.Count);
    }

    [Fact]
    public void PushToMuteCanTemporarilyOverrideAHeldPushToTalkHotkey()
    {
        var profile = Profile("Default", Mic("Headset", "F13", HotkeyMode.PushToTalk), Mic("Headset", "F14", HotkeyMode.PushToMute));
        Start(new AppConfig { Profiles = [profile] });

        _input.Down(Key.F13);
        Assert.False(_audio.IsMuted("headset"));
        _input.Down(Key.F14);
        Assert.True(_audio.IsMuted("headset"));
        _input.Up(Key.F14);
        Assert.False(_audio.IsMuted("headset"));
        _input.Up(Key.F13);
        _dispatcher.Advance(100);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void PushToTalkPlaysPttSounds()
    {
        Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "*RShift", HotkeyMode.PushToTalk))] });

        _input.Down(Key.ShiftRight);
        Assert.False(_audio.IsMuted("headset"));
        _input.Up(Key.ShiftRight);
        _dispatcher.Advance(100);

        Assert.True(_audio.IsMuted("headset"));
        Assert.Equal([SoundKind.PttOn, SoundKind.PttOff], _sound.Played);
        Assert.False(_tray.Last!.ClickToggles);
        Assert.False(_tray.Find("toggle")!.Enabled);
    }

    [Fact]
    public void PushToTalkCanPlayMuteSounds()
    {
        var profile = Profile("Default", Mic("Headset", "*RShift", HotkeyMode.PushToTalk));
        profile.Sound.Style = SoundStyle.MuteUnmute;
        Start(new AppConfig { Profiles = [profile] });

        _input.Down(Key.ShiftRight);
        _input.Up(Key.ShiftRight);
        _dispatcher.Advance(100);

        Assert.Equal([SoundKind.Unmute, SoundKind.Mute], _sound.Played);
    }

    [Fact]
    public void ToggleCanPlayPushToTalkSounds()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.Sound.Style = SoundStyle.PushToTalk;
        Start(new AppConfig { Profiles = [profile] });

        _input.Press(Key.ControlLeft, Key.KeyM);
        _input.Press(Key.ControlLeft, Key.KeyM);

        Assert.Equal([SoundKind.PttOff, SoundKind.PttOn], _sound.Played);
    }

    [Fact]
    public void SwitchingProfilesUnmutesTheOldMicrophonesAndShowsTheProfileOsd()
    {
        var service = Start(new AppConfig { Profiles = [Profile("A", Mic("Headset", "^M")), Profile("B", Mic("Webcam", "^W"))] });
        service.Controllers[0].SetMuted(true);

        _tray.Invoke("profile:B");

        Assert.False(_audio.IsMuted("headset"));
        Assert.Equal("B", service.ActiveProfile!.Name);
        Assert.Equal("Profile: B", _osd.Shown[^1].Text);
        Assert.True(_tray.Find("profile:B")!.Checked);

        _input.Press(Key.ControlLeft, Key.KeyM); // old profile's hotkey is gone
        Assert.False(_audio.IsMuted("headset"));
    }

    [Fact]
    public void MuteOnStartupMutesAtStart()
    {
        Start(new AppConfig { MuteOnStartup = true, Profiles = [Profile("A", Mic("Headset", "^M"))] });

        Assert.True(_audio.IsMuted("headset"));
        Assert.Empty(_sound.Played);
    }

    [Fact]
    public void ControllerChordWorksAsPushToTalk()
    {
        var mic = new MicrophoneConfig
        {
            Device = DeviceSelector.Named("Headset"),
            Mode = HotkeyMode.PushToTalk,
            ReleaseDelayMs = 0,
            MuteHotkey = new HotkeyDefinition { Keys = [Key.GamepadRightShoulder, Key.GamepadSouth], Passthrough = true },
        };
        Start(new AppConfig { Profiles = [Profile("Default", mic)] });
        Assert.True(_audio.IsMuted("headset"));

        var pad = _gamepads.Connect("DualSense", "054c:0ce6", GamepadLayout.PlayStation);
        pad.Set(Key.GamepadRightShoulder, true);
        pad.Set(Key.GamepadSouth, true);
        Assert.False(_audio.IsMuted("headset"));

        pad.Set(Key.GamepadRightShoulder, false);
        _dispatcher.Advance(50);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void LinkedControllersSwitchProfilesAndBack()
    {
        var couch = Profile("Couch", Mic("Webcam", "^W"));
        couch.LinkedGamepads = [new GamepadMatcher { Name = "DualSense", Id = "054c:0ce6" }];
        var service = Start(new AppConfig { DefaultProfile = "Default", Profiles = [Profile("Default", Mic("Headset", "^M")), couch] });

        var other = _gamepads.Connect("Xbox Controller", "045e:0b12", GamepadLayout.Xbox);
        Assert.Equal("Default", service.ActiveProfile!.Name);

        var pad = _gamepads.Connect("Wireless Controller", "054c:0ce6", GamepadLayout.PlayStation);
        Assert.Equal("Couch", service.ActiveProfile!.Name);

        _gamepads.Disconnect(pad);
        Assert.Equal("Default", service.ActiveProfile!.Name);
        _gamepads.Disconnect(other);
    }

    [Fact]
    public void TurningControllersOffStopsReadingThem()
    {
        var config = new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] };
        var service = Start(config);
        Assert.True(_gamepads.IsRunning);

        var updated = ConfigStore.Deserialize(ConfigStore.Serialize(config));
        updated.Hotkeys.Gamepads = false;
        service.ApplyConfig(updated);

        Assert.False(_gamepads.IsRunning);
        Assert.Empty(service.ConnectedGamepads);
    }

    [Fact]
    public void ControllerInputCountsAsActivityForTheIdleMute()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 60_000;
        Start(new AppConfig { Profiles = [profile] });
        var pad = _gamepads.Connect("Pad", null);

        _idle.Idle = TimeSpan.FromMinutes(5);
        pad.Set(Key.GamepadSouth, true);
        _dispatcher.Advance(1000);

        Assert.False(_audio.IsMuted("headset"));
    }

    [Fact]
    public void LinkedAppsSwitchProfilesAndBack()
    {
        var gaming = Profile("Gaming", Mic("Webcam", "^W"));
        gaming.LinkedApps = [new AppMatcher("game.exe")];
        var service = Start(new AppConfig { DefaultProfile = "Default", Profiles = [Profile("Default", Mic("Headset", "^M")), gaming] });

        var game = new AppInfo("game", 42);
        _windows.Visible.Add(game);
        _windows.Focus(game);
        Assert.Equal("Gaming", service.ActiveProfile!.Name);

        _windows.Visible.Clear();
        _dispatcher.Advance(3000);
        Assert.Equal("Default", service.ActiveProfile!.Name);
    }

    [Fact]
    public void SwitchingAwayFromALinkedProfileSticksUntilTheAppCloses()
    {
        var gaming = Profile("Gaming", Mic("Webcam", "^W"));
        gaming.LinkedApps = [new AppMatcher("game.exe")];
        var service = Start(new AppConfig { DefaultProfile = "Default", Profiles = [Profile("Default", Mic("Headset", "^M")), gaming] });
        var game = new AppInfo("game", 42);
        _windows.Visible.Add(game);
        _windows.Focus(game);
        Assert.Equal("Gaming", service.ActiveProfile!.Name);

        _tray.Invoke("profile:Default");
        _dispatcher.Advance(3000);
        _windows.Focus(game);
        Assert.Equal("Default", service.ActiveProfile!.Name); // not thrown back

        _windows.Visible.Clear();
        _dispatcher.Advance(3000);
        _windows.Visible.Add(game);
        _windows.Focus(game);
        Assert.Equal("Gaming", service.ActiveProfile!.Name); // relaunching switches again
    }

    [Fact]
    public void BackgroundLinkedAppsNeedForegroundOnlyOff()
    {
        var discord = Profile("Discord", Mic("Webcam", "^W"));
        discord.LinkedApps = [new AppMatcher("discord.exe")];
        var service = Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M")), discord] });
        _windows.Background.Add(new AppInfo("Discord", 7));

        _dispatcher.Advance(3000);
        Assert.Equal("Default", service.ActiveProfile!.Name);

        discord.LinkedAppsForegroundOnly = false;
        _dispatcher.Advance(3000);
        Assert.Equal("Discord", service.ActiveProfile!.Name);
    }

    [Fact]
    public void AutoExitAppsExitMicMute()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AutoExitApps = [new AppMatcher("VALORANT-Win64-Shipping.exe")];
        Start(new AppConfig { Profiles = [profile] });

        _windows.Focus(new AppInfo("VALORANT-Win64-Shipping.exe", 1));

        Assert.Contains("exit:0", _shell.Calls);
    }

    [Fact]
    public void PauseHotkeysWhileAppIsFocused()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.PauseHotkeysApps = [new AppMatcher("game")];
        var service = Start(new AppConfig { Profiles = [profile] });

        _windows.Focus(new AppInfo("game", 1));
        _input.Press(Key.ControlLeft, Key.KeyM);
        Assert.False(_audio.IsMuted("headset"));
        Assert.True(service.HotkeysPaused);

        _windows.Focus(new AppInfo("explorer", 2));
        _input.Press(Key.ControlLeft, Key.KeyM);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void AfkTimeoutMutes()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 60_000;
        Start(new AppConfig { Profiles = [profile] });

        _idle.Idle = TimeSpan.FromSeconds(30);
        _dispatcher.Advance(1000);
        Assert.False(_audio.IsMuted("headset"));

        _idle.Idle = TimeSpan.FromSeconds(61);
        _dispatcher.Advance(1000);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void AfkLeavesAnUnpluggedMicrophoneAloneWhileAway()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 60_000;
        Start(new AppConfig { Profiles = [profile] });
        _audio.Remove("headset");

        _idle.Idle = TimeSpan.FromSeconds(61);
        _dispatcher.Advance(1000);
        var lookups = _audio.ListCalls;
        _dispatcher.Advance(10_000);

        Assert.Equal(lookups, _audio.ListCalls);
    }

    [Fact]
    public void WatchLevelReportsTheLoudestMicrophoneUntilDisposed()
    {
        _audio.WithMeters();
        var service = Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] });
        var levels = new List<int>();

        var watch = service.WatchLevel([DeviceSelector.Named("Headset"), DeviceSelector.Named("Webcam")], levels.Add);
        var headset = _audio.Meters!["headset"];
        _audio.Meters["headset"].Report(10);
        _audio.Meters["webcam"].Report(40);
        _audio.Meters["headset"].Report(5);
        Assert.Equal([10, 40, 40], levels);

        watch.Dispose();
        Assert.True(headset.Disposed);
        Assert.True(_audio.Meters["webcam"].Disposed);
    }

    [Fact]
    public void AfkTimeoutMutesAutoMode()
    {
        var profile = Profile("Default", Mic("Headset", "^M", HotkeyMode.Auto));
        profile.AfkTimeoutMs = 15_000;
        Start(new AppConfig { Profiles = [profile] });
        _input.Press(Key.ControlLeft, Key.KeyM); // Auto: a tap toggles, here from muted to live
        Assert.False(_audio.IsMuted("headset"));

        _idle.Idle = TimeSpan.FromSeconds(16);
        _dispatcher.Advance(1000);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void TheActivityDotLightsOnlyAtItsThreshold()
    {
        _audio.WithMeters();
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.Overlay.Enabled = true;
        profile.Overlay.ActivityIndicator.Threshold = 30;
        Start(new AppConfig { Profiles = [profile] });

        // Rising noise below the threshold doesn't count, however much it jumps.
        _audio.Meters!["headset"].Report(5);
        _audio.Meters["headset"].Report(15);
        _audio.Meters["headset"].Report(29);
        _dispatcher.Advance(10);
        Assert.Empty(_overlay.Activity);

        _audio.Meters["headset"].Report(30);
        _dispatcher.Advance(10);
        Assert.Equal([true], _overlay.Activity);
    }

    [Fact]
    public void AfkCountsTheLastSecondsDownOnTheOverlay()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 60_000;
        profile.Overlay.Enabled = true;
        Start(new AppConfig { Profiles = [profile] });

        _idle.Idle = TimeSpan.FromSeconds(40);
        _dispatcher.Advance(1000);
        Assert.Empty(_overlay.Countdowns);

        _idle.Idle = TimeSpan.FromSeconds(52);
        _dispatcher.Advance(1000);
        _idle.Idle = TimeSpan.FromSeconds(57.5);
        _dispatcher.Advance(250);
        Assert.Equal([8, 3], _overlay.Countdowns);

        // Input stops it without muting.
        _idle.Idle = TimeSpan.FromSeconds(1);
        _dispatcher.Advance(250);
        Assert.Null(_overlay.Countdowns[^1]);
        Assert.False(_audio.IsMuted("headset"));

        _idle.Idle = TimeSpan.FromSeconds(59.5);
        _dispatcher.Advance(1000);
        Assert.Equal(1, _overlay.Countdowns[^1]);
        _idle.Idle = TimeSpan.FromSeconds(61);
        _dispatcher.Advance(250);
        Assert.True(_audio.IsMuted("headset"));
        Assert.Null(_overlay.Countdowns[^1]);
    }

    [Fact]
    public void AfkCountdownOnlyWhileUnmutedAndWhenEnabled()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 60_000;
        profile.Overlay.Enabled = true;
        Start(new AppConfig { Profiles = [profile] });
        _input.Press(Key.ControlLeft, Key.KeyM);

        _idle.Idle = TimeSpan.FromSeconds(55);
        _dispatcher.Advance(1000);
        Assert.Empty(_overlay.Countdowns);

        profile.AfkCountdown = false;
        _input.Press(Key.ControlLeft, Key.KeyM);
        _dispatcher.Advance(1000);
        Assert.Empty(_overlay.Countdowns);
    }

    [Fact]
    public void AfkSilenceMutesAfterNothingIsHeard()
    {
        _audio.WithMeters();
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 30_000;
        profile.AfkTrigger = AfkTrigger.Silence;
        Start(new AppConfig { Profiles = [profile] });
        var meter = _audio.Meters!["headset"];

        _dispatcher.Advance(20_000);
        meter.Report(50);
        _dispatcher.Advance(20_000);
        Assert.False(_audio.IsMuted("headset"));

        meter.Report(5); // below the threshold: background noise
        _dispatcher.Advance(11_000);
        Assert.True(_audio.IsMuted("headset"));

        // Unmuting starts the wait over instead of muting again at once.
        _input.Press(Key.ControlLeft, Key.KeyM);
        _dispatcher.Advance(1000);
        Assert.False(_audio.IsMuted("headset"));
    }

    [Fact]
    public void AfkNoInputAndSilenceWaitsForBoth()
    {
        _audio.WithMeters();
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 30_000;
        profile.AfkTrigger = AfkTrigger.NoInputAndSilence;
        Start(new AppConfig { Profiles = [profile] });

        _idle.Idle = TimeSpan.Zero; // typing, not talking
        _dispatcher.Advance(40_000);
        Assert.False(_audio.IsMuted("headset"));

        _idle.Idle = TimeSpan.FromSeconds(100); // talking, not typing
        _audio.Meters!["headset"].Report(50);
        _dispatcher.Advance(1000);
        Assert.False(_audio.IsMuted("headset"));

        _dispatcher.Advance(30_000);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void AfkSilenceFallsBackToInputWithoutALevelMeter()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.AfkTimeoutMs = 60_000;
        profile.AfkTrigger = AfkTrigger.Silence;
        Start(new AppConfig { Profiles = [profile] });

        _idle.Idle = TimeSpan.FromSeconds(61);
        _dispatcher.Advance(1000);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void OsdRespectsExcludeFullscreen()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.Osd.ExcludeFullscreen = true;
        Start(new AppConfig { Profiles = [profile] });
        _windows.Fullscreen = true;

        _input.Press(Key.ControlLeft, Key.KeyM);

        Assert.Empty(_osd.Shown);
        Assert.Single(_sound.Played);
    }

    [Fact]
    public void TrayClickTogglesAndAlternateOpensConfig()
    {
        Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] });

        _tray.Click();
        Assert.True(_audio.IsMuted("headset"));

        _tray.Invoke("settings", alternate: true);
        _tray.Invoke("settings");
        Assert.Equal(["config", "settings:"], _shell.Calls);
    }

    [Fact]
    public void TrayMenuNamesTheNextActionAndHidesASingleProfile()
    {
        Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] });
        Assert.Equal("Mute microphone", _tray.Find("toggle")!.Text);
        Assert.Null(_tray.Find("profiles"));
        Assert.Null(_tray.Find("overlay"));

        _tray.Invoke("toggle");

        Assert.True(_audio.IsMuted("headset"));
        Assert.Equal("Unmute microphone", _tray.Find("toggle")!.Text);
    }

    [Fact]
    public void TrayTogglesEachMicrophoneOnItsOwn()
    {
        Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"), Mic("Webcam", "^W"))] });

        _tray.Invoke("toggle:1");

        Assert.False(_audio.IsMuted("headset"));
        Assert.True(_audio.IsMuted("webcam"));
        Assert.StartsWith("Unmute", _tray.Find("toggle:1")!.Text, StringComparison.Ordinal);
        Assert.StartsWith("Mute", _tray.Find("toggle:0")!.Text, StringComparison.Ordinal);
        Assert.Contains("Muted", _tray.Last!.Tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void TrayShowsTheOverlayStateAndKeepsItInSyncWithCommands()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.Overlay.Enabled = true;
        var service = Start(new AppConfig { Profiles = [profile] });
        Assert.False(_tray.Find("overlay:hide")!.Checked);

        _tray.Invoke("overlay:hide");
        Assert.True(_tray.Find("overlay:hide")!.Checked);

        service.Execute(new CommandRequest { Words = ["overlay", "hide"] }); // already hidden: no-op
        service.Execute(new CommandRequest { Words = ["overlay", "unlock"] });
        Assert.True(_tray.Find("overlay:move")!.Checked);
        Assert.False(_tray.Find("overlay:hide")!.Checked); // unlocking shows it

        Assert.Equal(["hide", "show", "toggle-visible", "toggle-lock"], _overlay.Calls); // "hide" is the startup teardown
    }

    [Fact]
    public void FocusChangesPutTheOverlayBackOnTopOnlyWhileItIsOn()
    {
        var config = new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] };
        var service = Start(config);
        _windows.Focus(new AppInfo("game", 42));
        Assert.DoesNotContain("bring-to-front", _overlay.Calls);

        var withOverlay = ConfigStore.Deserialize(ConfigStore.Serialize(config));
        withOverlay.Profiles[0].Overlay.Enabled = true;
        service.ApplyConfig(withOverlay);
        _windows.Focus(new AppInfo("game", 42));
        Assert.Equal("bring-to-front", _overlay.Calls[^1]);
    }

    [Fact]
    public void TurningTheOverlayOffStopsItsUpdates()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.Overlay.Enabled = true;
        var config = new AppConfig { Profiles = [profile] };
        var service = Start(config);
        var withoutOverlay = ConfigStore.Deserialize(ConfigStore.Serialize(config));
        withoutOverlay.Profiles[0].Overlay.Enabled = false;
        service.ApplyConfig(withoutOverlay);
        _overlay.States.Clear();

        _input.Press(Key.ControlLeft, Key.KeyM);

        Assert.True(_audio.IsMuted("headset"));
        Assert.Equal("hide", _overlay.Calls[^1]);
        Assert.Empty(_overlay.States);
    }

    [Fact]
    public void SavingSettingsKeepsAHiddenOverlayHidden()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.Overlay.Enabled = true;
        var config = new AppConfig { Profiles = [profile] };
        var service = Start(config);
        _tray.Invoke("overlay:hide");

        service.ApplyConfig(ConfigStore.Deserialize(ConfigStore.Serialize(config)));

        Assert.True(_tray.Find("overlay:hide")!.Checked);
        Assert.Equal("toggle-visible", _overlay.Calls[^1]);
    }

    [Fact]
    public void TrayOffersAnAvailableUpdate()
    {
        var service = Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] });
        Assert.Null(_tray.Find("update"));

        service.SetAvailableUpdate("2.0.0");
        _tray.Invoke("update");

        Assert.Equal("Update to 2.0.0…", _tray.Find("update")!.Text);
        Assert.Equal(["about:True"], _shell.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllMicrophonesFollowOtherAppsUnlessTheMuteStateIsLocked(bool locked)
    {
        var mic = new MicrophoneConfig { Device = DeviceSelector.All, Mode = HotkeyMode.Toggle, MuteHotkey = Hk("^M") };
        var service = Start(new AppConfig { ForceMicrophoneState = locked, Profiles = [Profile("Default", mic)] });

        _audio.External("headset", muted: true);

        // Either way every device ends up in the same state: reverted when locked, followed when not.
        Assert.Equal(!locked, _audio.IsMuted("headset"));
        Assert.Equal(!locked, _audio.IsMuted("webcam"));
        Assert.Equal(locked ? MicState.Online : MicState.Muted, service.Controllers[0].State);
    }

    [Fact]
    public void AFreshConfigStaysLiveUntilTheAutoHotkeyIsSet()
    {
        var config = AppConfig.CreateDefault();
        config.Profiles[0].Microphones[0].Device = DeviceSelector.Named("Headset");
        var service = Start(config);
        Assert.False(_audio.IsMuted("headset"));

        var saved = ConfigStore.Deserialize(ConfigStore.Serialize(config));
        saved.Profiles[0].Microphones[0].MuteHotkey = Hk("*RShift");
        service.ApplyConfig(saved);

        Assert.True(_audio.IsMuted("headset"));
        Assert.Equal(MicState.Muted, service.Controllers[0].State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SavingSettingsKeepsTheMicrophoneState(bool muteOnStartup)
    {
        var config = new AppConfig { MuteOnStartup = muteOnStartup, Profiles = [Profile("Default", Mic("Headset", "^M"))] };
        var service = Start(config);
        service.Controllers[0].SetMuted(!muteOnStartup); // the opposite of what startup did
        _sound.Played.Clear();

        service.ApplyConfig(ConfigStore.Deserialize(ConfigStore.Serialize(config)));

        Assert.Equal(!muteOnStartup, _audio.IsMuted("headset"));
        Assert.Equal(!muteOnStartup ? MicState.Muted : MicState.Online, service.Controllers[0].State);
        Assert.Empty(_sound.Played);
    }

    [Fact]
    public void SavingSettingsKeepsAnAutoMicrophoneToggledOn()
    {
        var config = new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M", HotkeyMode.Auto))] };
        var service = Start(config);
        Assert.True(_audio.IsMuted("headset")); // Auto starts in its idle state
        service.Controllers[0].Toggle();
        Assert.False(_audio.IsMuted("headset"));

        service.ApplyConfig(ConfigStore.Deserialize(ConfigStore.Serialize(config)));

        Assert.False(_audio.IsMuted("headset"));
        Assert.Equal(MicState.Online, service.Controllers[0].State);
    }

    [Fact]
    public void ActionsRunOncePerProfileSwitchAndNotOnUnrelatedSettingChanges()
    {
        var profile = Profile("Default", Mic("Headset", "^M"));
        profile.Actions = [new OpenRgbActionConfig { MuteColor = "#FF0000", UnmuteColor = "#00FF00" }];
        var config = new AppConfig { Profiles = [profile, Profile("Other", Mic("Webcam", "^W"))] };
        var service = Start(config);
        Assert.Equal(["#00FF00"], _lighting.Colors);

        var saved = ConfigStore.Deserialize(ConfigStore.Serialize(config));
        saved.SwitchProfileOsd = false;
        service.ApplyConfig(saved);
        Assert.Single(_lighting.Colors);

        var edited = ConfigStore.Deserialize(ConfigStore.Serialize(saved)); // settings always send a copy
        ((OpenRgbActionConfig)edited.Profiles[0].Actions[0]).UnmuteColor = "#0000FF";
        service.ApplyConfig(edited);
        Assert.Equal(["#00FF00", "#0000FF"], _lighting.Colors);
    }

    [Fact]
    public void RenamingTheActiveProfileKeepsItActive()
    {
        var config = new AppConfig { DefaultProfile = "Default", Profiles = [Profile("Default", Mic("Headset", "^M")), Profile("Gaming", Mic("Headset", "^G"))] };
        var service = Start(config, "Gaming");
        service.Controllers[0].SetMuted(true);

        var renamed = ConfigStore.Deserialize(ConfigStore.Serialize(config));
        renamed.Profiles[1].Name = "Games";
        service.ApplyConfig(renamed);

        Assert.Equal("Games", service.ActiveProfile!.Name);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void ShutdownUnmutes()
    {
        var service = Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"))] });
        service.Controllers[0].SetMuted(true);

        service.Shutdown();

        Assert.False(_audio.IsMuted("headset"));
    }

    // ------------------------------------------------------------------ Commands

    private CommandResponse Run(params string[] args) => _service!.Execute(CommandLineParser.Parse(args).Command!);

    [Fact]
    public void CommandsControlMicrophones()
    {
        Start(new AppConfig { Profiles = [Profile("Default", Mic("Headset", "^M"), Mic("Webcam", "^W"))] });

        Assert.Equal(0, Run("mute", "--mic", "2").ExitCode);
        Assert.True(_audio.IsMuted("webcam"));
        Assert.False(_audio.IsMuted("headset"));

        Assert.Equal(0, Run("status").ExitCode);           // one is unmuted
        Run("mute");
        Assert.Equal(1, Run("status").ExitCode);           // all muted
        Run("toggle", "--mic", "name~C920", "--quiet");
        Assert.False(_audio.IsMuted("webcam"));
        Assert.Contains("\"state\":\"unmuted\"", Run("status", "--json").Output);
    }

    [Fact]
    public void PttCommandsWorkWithToggleMicrophones()
    {
        var service = Start(new AppConfig { MuteOnStartup = true, Profiles = [Profile("Default", Mic("Headset", "^M"))] });

        Run("ptt", "press");
        Assert.False(_audio.IsMuted("headset"));
        Run("ptt", "release");
        Assert.False(_audio.IsMuted("headset"));
        _dispatcher.Advance(100);
        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void PttTimeoutReleases()
    {
        Start(new AppConfig { MuteOnStartup = true, Profiles = [Profile("Default", Mic("Headset", "^M"))] });

        Run("ptt", "press", "--timeout", "5000");
        _dispatcher.Advance(5000);

        Assert.True(_audio.IsMuted("headset"));
    }

    [Fact]
    public void ProfileCommands()
    {
        var service = Start(new AppConfig { Profiles = [Profile("A", Mic("Headset", "^M")), Profile("B", Mic("Webcam", "^W"))] });

        Run("profile", "next");
        Assert.Equal("B", service.ActiveProfile!.Name);
        Run("profile", "a");
        Assert.Equal("A", service.ActiveProfile!.Name);
        Assert.Contains("* A (default)", Run("profile", "list").Output);
        Assert.Equal(1, Run("profile", "Nope").ExitCode);
    }

    [Fact]
    public void UnknownMicrophonesAndCommandsFail()
    {
        Start(new AppConfig { Profiles = [Profile("A", Mic("Headset", "^M"))] });

        Assert.Equal(2, Run("mute", "--mic", "does-not-exist").ExitCode);
        Assert.Equal(2, Run("mute", "--mic", "vm::").ExitCode);
        Assert.Equal(64, _service!.Execute(new CommandRequest { Words = ["dance"] }).ExitCode);
    }

    [Fact]
    public void CommandsCanTargetDevicesOutsideTheProfile()
    {
        Start(new AppConfig { Profiles = [Profile("A", Mic("Headset", "^M"))] });

        Run("mute", "--mic", "Microphone (C920 HD Pro Webcam)");

        Assert.True(_audio.IsMuted("webcam"));
    }
}