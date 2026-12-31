using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Tests.Config;

public sealed class ConfigStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("micmute-test-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void CreatesDefaultConfigOnFirstRun()
    {
        using var store = new ConfigStore(AppPaths.InDirectory(_dir));

        var result = store.Load();

        Assert.Equal(ConfigLoadStatus.Created, result.Status);
        Assert.Single(result.Config.Profiles);
        Assert.Equal("Default", result.Config.DefaultProfile);
        Assert.True(File.Exists(Path.Combine(_dir, "config.json")));
    }

    [Fact]
    public void RoundTripsEveryFeature()
    {
        var config = AppConfig.CreateDefault();
        var profile = config.Profiles[0];
        profile.Microphones =
        [
            new MicrophoneConfig
            {
                Device = DeviceSelector.Named("Headset Microphone (Razer Barracuda X)", "{0.0.1.00000000}.{abc}"),
                Mode = HotkeyMode.Auto,
                HoldAction = HoldAction.Mute,
                MuteHotkey = new HotkeyDefinition { Keys = [Key.ShiftRight], Wildcard = true, Legacy = "*RShift" },
            },
            new MicrophoneConfig
            {
                Device = new DeviceSelector { Kind = DeviceKind.Voicemeeter, Name = "Strip[0]", Property = "A1" },
                Mode = HotkeyMode.Separate,
                MuteHotkey = new HotkeyDefinition { Keys = [Key.Control, Key.KeyM] },
                UnmuteHotkey = new HotkeyDefinition { Keys = [Key.Control, Key.KeyU] },
            },
        ];
        profile.Actions =
        [
            new ProgramActionConfig { Program = "notify-send", Args = "${microphone.state}" },
            new ShellActionConfig { Shell = "pwsh", Script = "Write-Host 'hi'" },
            new ShellActionConfig { Shell = "bash", Script = "echo $MICMUTE_MIC_STATE" },
            new AuraSyncActionConfig { MuteColor = "#FF0000", UnmuteColor = "#00FF00" },
            new OpenRgbActionConfig { DeviceFilter = "Keyboard" },
            new OpenRgbActionConfig { Devices = [new() { Name = "Corsair K70 RGB", Zones = ["Logo"] }, new() { Name = "Logitech G502" }] },
        ];
        profile.Overlay.Positions = [new ScreenPosition { DisplayId = "edid:DEL-1234-ABC", X = 0.96, Y = 0.05 }];
        profile.LinkedApps = [new AppMatcher("firefox.exe")];
        profile.Sound.Style = SoundStyle.PushToTalk;
        profile.AfkTimeoutMs = 120_000;
        profile.AfkTrigger = AfkTrigger.NoInputAndSilence;
        config.Hotkeys.LinuxBackend = LinuxHotkeyBackend.Portal;

        var json = ConfigStore.Serialize(config);
        var back = ConfigStore.Deserialize(json);

        Assert.Equal(json, ConfigStore.Serialize(back));
        Assert.Contains("\"Shell\": \"pwsh\"", json);
        Assert.Contains("\"Mode\": \"Auto\"", json);
        Assert.Contains("\"HoldAction\": \"Mute\"", json);
        Assert.DoesNotContain("Hybrid", json);
        Assert.Contains("\"ShiftRight\"", json);
        Assert.IsType<ShellActionConfig>(back.Profiles[0].Actions[2]);
        Assert.Equal(LinuxHotkeyBackend.Portal, back.Hotkeys.LinuxBackend);
        Assert.Contains("\"Style\": \"PushToTalk\"", json);
        Assert.Contains("\"AfkTrigger\": \"NoInputAndSilence\"", json);
        Assert.Equal(SoundStyle.PushToTalk, back.Profiles[0].Sound.Style);
        var rgb = Assert.IsType<OpenRgbActionConfig>(back.Profiles[0].Actions[5]);
        Assert.Equal(["Logo"], rgb.Devices![0].Zones);
        Assert.Null(rgb.Devices[1].Zones);
        Assert.Null(((OpenRgbActionConfig)back.Profiles[0].Actions[4]).Devices);
    }

    [Fact]
    public void NewMicrophonesUseAutoAndHoldToTalk()
    {
        var mic = AppConfig.CreateDefault().Profiles[0].Microphones[0];

        Assert.Equal(HotkeyMode.Auto, mic.Mode);
        Assert.Equal(HoldAction.Unmute, mic.HoldAction);
    }

    [Fact]
    public void ConfigWithoutSoundStyleMatchesTheHotkey()
    {
        var back = ConfigStore.Deserialize("""{ "Profiles": [ { "Name": "Default", "Sound": { "Enabled": true } } ] }""");

        Assert.Equal(SoundStyle.MatchHotkey, back.Profiles[0].Sound.Style);
    }

    [Fact]
    public void ConfigWithoutAfkTriggerWatchesInputAndCountsDown()
    {
        var back = ConfigStore.Deserialize("""{ "Profiles": [ { "Name": "Default", "AfkTimeoutMs": 300000 } ] }""");

        Assert.Equal(AfkTrigger.NoInput, back.Profiles[0].AfkTrigger);
        Assert.True(back.Profiles[0].AfkCountdown);
        Assert.Equal(20, back.Profiles[0].AfkSilenceThreshold);
    }

    [Fact]
    public void OverlayStaysOverFullscreenGamesUnlessTurnedOff()
    {
        var before = ConfigStore.Deserialize("""{ "Profiles": [ { "Name": "Default", "Overlay": { "Enabled": true } } ] }""");
        var off = ConfigStore.Deserialize("""{ "Profiles": [ { "Name": "Default", "Overlay": { "OverFullscreen": false } } ] }""");

        Assert.True(before.Profiles[0].Overlay.OverFullscreen);
        Assert.False(off.Profiles[0].Overlay.OverFullscreen);
    }

    [Fact]
    public void PreservesUnknownProperties()
    {
        var json = """{ "SchemaVersion": 2, "Profiles": [ { "Name": "A", "FutureThing": 5 } ], "SomethingNew": true }""";

        var config = ConfigStore.Deserialize(json);
        var output = ConfigStore.Serialize(config);

        Assert.Contains("SomethingNew", output);
        Assert.Contains("FutureThing", output);
    }

    [Fact]
    public void AcceptsDiscriminatorAnywhereAndComments()
    {
        var json = """
            {
              // hand edited
              "SchemaVersion": 2,
              "Profiles": [ { "Name": "A", "Actions": [ { "Script": "x", "Type": "Shell" } ] } ],
            }
            """;

        var config = ConfigStore.Deserialize(json);

        Assert.IsType<ShellActionConfig>(Assert.Single(config.Profiles[0].Actions));
    }

    [Fact]
    public void NormalizeFixesInvalidDefaultsAndDuplicateNames()
    {
        var config = new AppConfig
        {
            DefaultProfile = "Missing",
            Profiles = [new ProfileConfig { Name = "A" }, new ProfileConfig { Name = "A", VolumeLock = 0 }],
        };

        config.Normalize();

        Assert.Equal("A", config.DefaultProfile);
        Assert.Equal(["A", "A (2)"], config.Profiles.Select(p => p.Name));
        Assert.Null(config.Profiles[1].VolumeLock);
        Assert.All(config.Profiles, p => Assert.Single(p.Microphones));
    }

    [Fact]
    public void ReportsParseFailuresWithoutOverwritingTheFile()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{ not json");
        using var store = new ConfigStore(AppPaths.InDirectory(_dir));

        var result = store.Load();

        Assert.Equal(ConfigLoadStatus.Failed, result.Status);
        Assert.Equal("{ not json", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("""{ "Profiles": [ }""")]
    [InlineData("""{ "Profiles": [null] }""")]
    [InlineData("""{ "Profiles": [{ "Microphones": null }] }""")]
    [InlineData("""{ "Profiles": [{ "Microphones": [null] }] }""")]
    [InlineData("""{ "Profiles": [{ "Overlay": null }] }""")]
    [InlineData("""{ "Profiles": [{ "LinkedApps": [null] }] }""")]
    public void KeepsAnUnreadableConfigBeforeDefaultsAreSavedOverIt(string json)
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, json);
        using var store = new ConfigStore(AppPaths.InDirectory(_dir));

        var result = store.Load();
        Assert.Equal(ConfigLoadStatus.Failed, result.Status);
        Assert.Equal(json, File.ReadAllText(path));
        store.Save(result.Config);

        var copy = Assert.Single(Directory.GetFiles(_dir, "config.unreadable-*.json"));
        Assert.Equal(json, File.ReadAllText(copy));
    }

    [Fact]
    public void NullProfileNamesStillGetDefaults()
    {
        var config = ConfigStore.Deserialize("""{ "DefaultProfile": null, "Profiles": [{ "Name": null }] }""");

        config.Normalize();

        Assert.Equal("Profile", Assert.Single(config.Profiles).Name);
        Assert.Equal("Profile", config.DefaultProfile);
    }

    [Theory]
    [InlineData("firefox.exe", "firefox", true)]
    [InlineData("Firefox.EXE", "firefox.exe", true)]
    [InlineData("firefox", "firefox.exe", true)]
    [InlineData("VALORANT-Win64-Shipping.exe", "valorant-win64-shipping.exe", true)]
    [InlineData("firefox.exe", "firefox-esr", false)]
    [InlineData("", "firefox", false)]
    public void AppMatcherIgnoresCaseAndExeSuffix(string match, string candidate, bool expected) =>
        Assert.Equal(expected, new AppMatcher(match).IsMatch(candidate));
}