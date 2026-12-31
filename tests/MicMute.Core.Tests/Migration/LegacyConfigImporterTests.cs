using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;

namespace MicMute.Core.Tests.Migration;

public sealed class LegacyConfigImporterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("micmute-migration-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "TestData", "v1", name);

    private static (AppConfig Config, MigrationReport Report) Import(string fixture, LegacyImportOptions? options = null)
    {
        var path = Fixture(fixture);
        var importer = new LegacyConfigImporter(options);
        var text = File.ReadAllText(path);
        Assert.True(importer.IsLegacy(text, path));
        var result = importer.Import(text, path);
        result.Config.Normalize();
        return result;
    }

    [Fact]
    public void ImportsGlobalOptions()
    {
        var (config, report) = Import("full_1.3.5.json");

        Assert.Equal("1.3.5", config.MigratedFrom);
        Assert.Equal("Gaming", config.DefaultProfile);
        Assert.True(config.MuteOnStartup);           // stored as the string "1"
        Assert.False(config.SwitchProfileOsd);
        Assert.True(config.ForceMicrophoneState);
        Assert.False(config.NotifyForAdminApps);
        Assert.Equal(ThemePreference.Dark, config.Theme);
        Assert.Null(config.Language);                 // 1.x was English-only: follow the system language
        Assert.Equal(UpdateCheckMode.On, config.UpdateCheck);      // -1: never chosen, so on by default
        Assert.True(config.Integrations.Voicemeeter.Enabled);
        Assert.Equal(@"C:\Program Files (x86)\VB\Voicemeeter", config.Integrations.Voicemeeter.Path);
        Assert.Equal(["Gaming", "Discord", "Broken"], config.Profiles.Select(p => p.Name));
        Assert.True(report.HasWarnings);
    }

    [Fact]
    public void ImportsMicrophonesAndHotkeys()
    {
        var gaming = Import("full_1.3.5.json").Config.Profiles[0];

        var headset = gaming.Microphones[0];
        Assert.Equal(DeviceKind.Named, headset.Device.Kind);
        Assert.Equal("Headset Microphone (Razer Barracuda X)", headset.Device.Name);
        Assert.Equal(HotkeyMode.Auto, headset.Mode);          // PushToTalk + HybridPTT
        Assert.Equal(HoldAction.Unmute, headset.HoldAction);
        Assert.Equal([Key.ShiftRight], headset.MuteHotkey!.Keys);
        Assert.True(headset.MuteHotkey.Passthrough);
        Assert.True(headset.MuteHotkey.Wildcard);
        Assert.Null(headset.UnmuteHotkey);

        var strip = gaming.Microphones[1];
        Assert.Equal(DeviceKind.Voicemeeter, strip.Device.Kind);
        Assert.Equal("Strip[0]", strip.Device.Name);
        Assert.Equal("A1", strip.Device.Property);
        Assert.Equal(HotkeyMode.Separate, strip.Mode);
        Assert.Equal([Key.ControlLeft, Key.KeyM], strip.MuteHotkey!.Keys);
        Assert.Equal([Key.ControlLeft, Key.KeyU], strip.UnmuteHotkey!.Keys);
    }

    [Fact]
    public void ImportsPushToMuteOnAllMicrophonesAndEmptyActionObjects()
    {
        var discord = Import("full_1.3.5.json").Config.Profiles[1];

        var mic = Assert.Single(discord.Microphones);
        Assert.Equal(DeviceKind.All, mic.Device.Kind);
        Assert.Equal(HotkeyMode.PushToMute, mic.Mode);
        Assert.Equal([Key.MouseX1], mic.MuteHotkey!.Keys);
        Assert.Empty(discord.Actions);                 // "MicrophoneActions": {}
        Assert.Null(discord.VolumeLock);               // 0 = off
        Assert.Null(discord.Sound.Device);             // "Default"
        Assert.Equal(300_000, discord.AfkTimeoutMs);   // already milliseconds
        Assert.Equal("discord.exe", Assert.Single(discord.LinkedApps).Match);
        Assert.True(discord.LinkedAppsForegroundOnly);
        Assert.True(discord.Overlay.ActivityIndicator.Enabled); // pre-1.3.3 defaults
        Assert.Equal(20, discord.Overlay.ActivityIndicator.Threshold);
        Assert.Empty(discord.Overlay.Positions);       // -1/-1 = default position
    }

    [Fact]
    public void ImportsActions()
    {
        var (config, report) = Import("full_1.3.5.json");
        var actions = config.Profiles[0].Actions;

        Assert.Equal(3, actions.Count);
        var ps = Assert.IsType<ShellActionConfig>(actions[0]);
        Assert.Equal("powershell", ps.Shell);
        Assert.Contains("ünïcødé", ps.Script);
        Assert.Contains("${microphone.state}", ps.Script);
        Assert.StartsWith("$microphone = @{", ps.Script);

        var program = Assert.IsType<ProgramActionConfig>(actions[1]);
        Assert.Equal(@"C:\Tools\notify.exe", program.Program);
        Assert.Equal("--state ${microphone.state} --name \"${microphone.name}\"", program.Args);

        var aura = Assert.IsType<AuraSyncActionConfig>(actions[2]);
        Assert.Equal("#FF0000", aura.MuteColor);
        Assert.Equal("#00FF00", aura.UnmuteColor);

        Assert.Contains(report.Notes, n => n.Kind == MigrationNoteKind.Unsupported && n.Message.Contains("Aura Sync"));
        Assert.Contains(report.Notes, n => n.Kind == MigrationNoteKind.Unsupported && n.Message.Contains("Teleport"));
    }

    [Fact]
    public void ImportsFeedbackAndAutomation()
    {
        var gaming = Import("full_1.3.5.json").Config.Profiles[0];

        Assert.Equal(300_000, gaming.AfkTimeoutMs);    // 5 = legacy minutes
        Assert.All(gaming.Microphones, m => Assert.Equal(250, m.ReleaseDelayMs));
        Assert.Equal(80, gaming.VolumeLock);
        Assert.True(gaming.Sound.Enabled);
        Assert.True(gaming.Sound.UseCustomSounds);     // inherited from the root "UseCustomSounds"
        Assert.Equal(SoundStyle.MatchHotkey, gaming.Sound.Style); // 1.x picked the sounds by hotkey type
        Assert.Equal("Speakers (Realtek(R) Audio)", gaming.Sound.Device);
        Assert.True(gaming.Osd.Enabled);
        Assert.True(gaming.Osd.ExcludeFullscreen);
        Assert.False(gaming.Osd.UseSystemOsd);         // had a custom position
        Assert.Null(gaming.Osd.Position);              // no converter available → default
        Assert.False(gaming.LinkedAppsForegroundOnly);
        Assert.Equal("VALORANT-Win64-Shipping.exe", Assert.Single(gaming.AutoExitApps).Match);

        Assert.True(gaming.Overlay.Enabled);
        Assert.Equal(OverlayShowWhen.Muted, gaming.Overlay.ShowWhen);  // "1"
        Assert.Equal(OverlayTheme.Light, gaming.Overlay.Theme);        // "1"
        Assert.Equal(64, gaming.Overlay.Size);                         // "64"
        Assert.True(gaming.Overlay.UseCustomIcons);
        Assert.True(gaming.Overlay.OverFullscreen);                    // not in 1.x: stays on top, as it did
        Assert.False(gaming.Overlay.ActivityIndicator.Enabled);
        Assert.Equal(35, gaming.Overlay.ActivityIndicator.Threshold);
        Assert.Equal(2, gaming.Overlay.Positions.Count);
    }

    [Fact]
    public void UsesPlatformHooksForDisplaysAndPositions()
    {
        var options = new LegacyImportOptions
        {
            DisplayIdMapper = id => id.StartsWith("DELL", StringComparison.Ordinal) ? "edid:DEL-41B0-ABC1234" : null,
            AbsolutePositionConverter = (x, y) => new ScreenPosition { DisplayId = "edid:DEL-41B0-ABC1234", X = x / 1920.0, Y = y / 1080.0 },
        };

        var gaming = Import("full_1.3.5.json", options).Config.Profiles[0];

        Assert.Equal("edid:DEL-41B0-ABC1234", gaming.Overlay.Positions[0].DisplayId);
        Assert.Equal(0.5, gaming.Overlay.Positions[0].X);
        Assert.Equal("Generic PnP Monitor_", gaming.Overlay.Positions[1].DisplayId); // unknown → kept for runtime matching
        Assert.NotNull(gaming.Osd.Position);
        Assert.Equal(145 / 1920.0, gaming.Osd.Position!.X, 6);
    }

    [Fact]
    public void KeepsUnparseableHotkeysForReRecording()
    {
        var (config, report) = Import("full_1.3.5.json");
        var broken = config.Profiles[2];

        var mic = Assert.Single(broken.Microphones);
        Assert.Equal(DeviceKind.Default, mic.Device.Kind);   // "capture"
        Assert.True(mic.MuteHotkey!.IsEmpty);
        Assert.Equal("Foo & Bar & Baz", mic.MuteHotkey.Legacy);
        Assert.Contains(report.Notes, n => n.Kind == MigrationNoteKind.Warning && n.Profile == "Broken");
    }

    [Fact]
    public void ImportsTheBundledV12Sample()
    {
        var (config, report) = Import("sample_1.2.json");

        Assert.Equal("Default", config.DefaultProfile);
        var firefox = config.Profiles[1];
        Assert.Equal(DeviceKind.Default, firefox.Microphones[0].Device.Kind);
        Assert.Equal([Key.Control, Key.KeyF], firefox.Microphones[0].MuteHotkey!.Keys);
        Assert.Equal(HotkeyMode.Toggle, firefox.Microphones[0].Mode);
        Assert.Equal("VoiceMeeter Output (VB-Audio VoiceMeeter VAIO)", firefox.Microphones[1].Device.Name);
        Assert.Equal(50, firefox.Microphones[0].ReleaseDelayMs);
        Assert.Equal("firefox.exe", firefox.LinkedApps[0].Match);
        Assert.Contains(report.Notes, n => n.Message.Contains("UpdateWithSystem"));
    }

    [Fact]
    public void ImportsSingleMicrophoneProfilesFromV11()
    {
        var (config, _) = Import("single_mic_1.1.json");

        var firefox = config.Profiles[1];
        var mic = Assert.Single(firefox.Microphones);
        Assert.Equal("Microphone (AmazonBasics Desktop Mini Mic)", mic.Device.Name);
        Assert.Equal(HotkeyMode.PushToTalk, mic.Mode);
        Assert.Equal([Key.ShiftRight], mic.MuteHotkey!.Keys);
    }

    [Fact]
    public void ImportsThePreProfilesIni()
    {
        var (config, _) = Import("pre_profiles.ini");

        var profile = Assert.Single(config.Profiles);
        Assert.Equal("Default", profile.Name);
        Assert.Equal(300_000, profile.AfkTimeoutMs);
        Assert.True(profile.Osd.ExcludeFullscreen);
        Assert.True(profile.Sound.Enabled);
        var mic = Assert.Single(profile.Microphones);
        Assert.Equal("Microphone (AmazonBasics Desktop Mini Mic)", mic.Device.Name);
        Assert.Equal(HotkeyMode.Toggle, mic.Mode);
        Assert.Equal([Key.ShiftRight], mic.MuteHotkey!.Keys);
    }

    [Fact]
    public void DoesNotTreatV2ConfigsAsLegacy()
    {
        var importer = new LegacyConfigImporter();
        Assert.False(importer.IsLegacy("""{ "SchemaVersion": 2, "Profiles": [] }""", "config.json"));
        Assert.False(importer.IsLegacy("not json", "config.json"));
    }

    [Fact]
    public void NullProfilesUseConfigRecoveryEvenWithLegacyImportEnabled()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "TestData", "v2", "null-profiles.json");
        var paths = AppPaths.InDirectory(_dir);
        File.Copy(fixture, paths.ConfigFile);
        using var store = new ConfigStore(paths, new LegacyConfigImporter());

        var result = store.Load();

        Assert.Equal(ConfigLoadStatus.Failed, result.Status);
        Assert.Null(result.Migration);
        var copy = Assert.Single(Directory.GetFiles(_dir, "config.unreadable-*.json"));
        Assert.Equal(File.ReadAllText(fixture), File.ReadAllText(copy));
        Assert.Equal(File.ReadAllText(fixture), File.ReadAllText(paths.ConfigFile));
    }

    [Fact]
    public void ConfigStoreMigratesInPlaceAndKeepsABackup()
    {
        var configPath = Path.Combine(_dir, "config.json");
        File.Copy(Fixture("full_1.3.5.json"), configPath);
        File.WriteAllText(Path.Combine(_dir, "mute.wav"), "RIFF");
        var paths = AppPaths.InDirectory(_dir);
        using var store = new ConfigStore(paths, new LegacyConfigImporter(new LegacyImportOptions { AssetDestinationDirectory = _dir }));

        var result = store.Load();

        Assert.Equal(ConfigLoadStatus.Migrated, result.Status);
        Assert.IsType<MigrationReport>(result.Migration);
        Assert.True(File.Exists(Path.Combine(_dir, "config.v1.backup.json")));
        Assert.Contains("\"SchemaVersion\": 2", File.ReadAllText(configPath));
        Assert.True(File.Exists(Path.Combine(_dir, "sounds", "mute.wav")));

        // Second load is a plain v2 load.
        using var again = new ConfigStore(paths, new LegacyConfigImporter());
        Assert.Equal(ConfigLoadStatus.Loaded, again.Load().Status);
    }

    [Fact]
    public void ImportLegacyReplacesTheCurrentConfigFromAnyFolder()
    {
        var paths = AppPaths.InDirectory(Path.Combine(_dir, "v2"));
        using var store = new ConfigStore(paths, new LegacyConfigImporter(new LegacyImportOptions { AssetDestinationDirectory = paths.ConfigDirectory }));
        store.Load();

        var result = store.ImportLegacy(Fixture("full_1.3.5.json"));

        Assert.Equal(ConfigLoadStatus.Migrated, result.Status);
        Assert.Equal(3, result.Config.Profiles.Count);
        Assert.True(File.Exists(Path.Combine(paths.ConfigDirectory, "config.v1.backup.json")));
        Assert.Equal(ConfigLoadStatus.Loaded, store.Load().Status);
        Assert.Equal(3, store.Load().Config.Profiles.Count);
    }

    [Fact]
    public void ImportLegacyLeavesTheConfigAloneForAFileThatIsNotOne()
    {
        var paths = AppPaths.InDirectory(Path.Combine(_dir, "v2"));
        using var store = new ConfigStore(paths, new LegacyConfigImporter());
        var current = store.Load().Config;
        var before = File.ReadAllText(paths.ConfigFile);
        var other = Path.Combine(_dir, "other.json");
        File.WriteAllText(other, ConfigStore.Serialize(current));

        var result = store.ImportLegacy(other);

        Assert.Equal(ConfigLoadStatus.Failed, result.Status);
        Assert.Equal(ConfigStore.NotLegacyError, result.Error);
        Assert.Equal(before, File.ReadAllText(paths.ConfigFile));
        Assert.False(File.Exists(Path.Combine(paths.ConfigDirectory, "config.v1.backup.json")));
    }

    [Fact]
    public void LocatorFindsConfigsInExtraDirectories()
    {
        File.WriteAllText(Path.Combine(_dir, "config.json"), "{}");

        Assert.Contains(Path.Combine(_dir, "config.json"), LegacyConfigLocator.FindCandidates([_dir]));
    }
}