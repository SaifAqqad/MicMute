using MicMute.Core.Config;

namespace MicMute.Core.Tests.Migration;

/// <summary>
/// Earlier 2.0 configs stored Auto as push-to-talk/mute plus a "Hybrid" flag, and had one release
/// delay per profile instead of one per microphone.
/// </summary>
public sealed class BetaConfigUpgradeTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("micmute-upgrade-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private AppConfig Load()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "TestData", "v2", "beta.json"), Path.Combine(_dir, "config.json"));
        using var store = new ConfigStore(AppPaths.InDirectory(_dir));
        var result = store.Load();
        Assert.Equal(ConfigLoadStatus.Loaded, result.Status);
        return result.Config;
    }

    [Fact]
    public void HybridPushModesBecomeAutoWithTheMatchingHoldAction()
    {
        var mics = Load().Profiles[0].Microphones;

        Assert.Equal((HotkeyMode.Auto, HoldAction.Unmute), (mics[0].Mode, mics[0].HoldAction));
        Assert.Equal((HotkeyMode.Auto, HoldAction.Mute), (mics[1].Mode, mics[1].HoldAction));
        Assert.Equal(HotkeyMode.PushToTalk, mics[2].Mode);
        Assert.Equal(HotkeyMode.Toggle, mics[3].Mode);
        Assert.All(mics, m => Assert.False(m.Hybrid));
    }

    [Fact]
    public void TheProfileReleaseDelayMovesToEveryMicrophone()
    {
        var profiles = Load().Profiles;

        Assert.All(profiles[0].Microphones, m => Assert.Equal(250, m.ReleaseDelayMs));
        Assert.Equal(100, profiles[1].Microphones[0].ReleaseDelayMs);   // no delay saved: the default
        Assert.All(profiles, p => Assert.Null(p.PttDelayMs));
    }

    [Fact]
    public void TheOldSettingsAreNotWrittenBack()
    {
        var json = ConfigStore.Serialize(Load());

        Assert.DoesNotContain("Hybrid", json);
        Assert.DoesNotContain("PttDelayMs", json);
        Assert.Contains("\"ReleaseDelayMs\": 250", json);
        Assert.Contains("\"Mode\": \"Auto\"", json);
        Assert.Contains("\"HoldAction\": \"Mute\"", json);
    }
}