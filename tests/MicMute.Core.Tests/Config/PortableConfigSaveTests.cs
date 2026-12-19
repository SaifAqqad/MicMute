using MicMute.Core.Config;
using System.Diagnostics;

namespace MicMute.Core.Tests.Config;

/// <summary>
/// A portable config.json may be a hard link that Scoop keeps across updates, so saves must write
/// into the file rather than replace it.
/// </summary>
public sealed class PortableConfigSaveTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("micmute-test-").FullName;
    private readonly string _persist = Directory.CreateTempSubdirectory("micmute-persist-").FullName;

    private string ConfigFile => Path.Combine(_dir, "config.json");

    private string PendingFile => Path.Combine(_dir, ".config.json.saving");

    public void Dispose()
    {
        Directory.Delete(_dir, recursive: true);
        Directory.Delete(_persist, recursive: true);
    }

    [Fact]
    public void SavesKeepAHardLinkedConfigInStep()
    {
        var persisted = Path.Combine(_persist, "config.json");
        File.WriteAllText(persisted, "");
        HardLink(persisted, ConfigFile);
        using var store = new ConfigStore(AppPaths.InDirectory(_dir, portable: true));

        var result = store.Load();
        result.Config.Profiles[0].AfkTimeoutMs = 90_000;
        store.Save(result.Config);

        Assert.Equal(ConfigLoadStatus.Created, result.Status);
        Assert.Equal(File.ReadAllText(ConfigFile), File.ReadAllText(persisted));
        Assert.Equal(90_000, ConfigStore.Deserialize(File.ReadAllText(persisted)).Profiles[0].AfkTimeoutMs);
        Assert.False(File.Exists(PendingFile));
    }

    [Fact]
    public void ShorterSavesLeaveNoOldTextBehind()
    {
        var config = AppConfig.CreateDefault();
        config.Profiles.Add(new ProfileConfig { Name = "A profile with a long name to make the file longer" });
        ConfigStore.WriteInPlace(ConfigFile, ConfigStore.Serialize(config));

        ConfigStore.WriteInPlace(ConfigFile, ConfigStore.Serialize(AppConfig.CreateDefault()));

        Assert.Single(ConfigStore.Deserialize(File.ReadAllText(ConfigFile)).Profiles);
    }

    [Fact]
    public void FinishesASaveThatWasCutShort()
    {
        File.WriteAllText(ConfigFile, ConfigStore.Serialize(AppConfig.CreateDefault()));
        var saved = AppConfig.CreateDefault();
        saved.Profiles[0].AfkTimeoutMs = 90_000;
        File.WriteAllText(PendingFile, ConfigStore.Serialize(saved));
        using var store = new ConfigStore(AppPaths.InDirectory(_dir, portable: true));

        var result = store.Load();

        Assert.Equal(ConfigLoadStatus.Loaded, result.Status);
        Assert.Equal(90_000, result.Config.Profiles[0].AfkTimeoutMs);
        Assert.False(File.Exists(PendingFile));
    }

    [Fact]
    public void DropsASideFileThatWasCutShortItself()
    {
        var config = AppConfig.CreateDefault();
        config.Profiles[0].AfkTimeoutMs = 90_000;
        File.WriteAllText(ConfigFile, ConfigStore.Serialize(config));
        File.WriteAllText(PendingFile, "{ \"Profiles\": [");
        using var store = new ConfigStore(AppPaths.InDirectory(_dir, portable: true));

        var result = store.Load();

        Assert.Equal(ConfigLoadStatus.Loaded, result.Status);
        Assert.Equal(90_000, result.Config.Profiles[0].AfkTimeoutMs);
        Assert.False(File.Exists(PendingFile));
    }

    private static void HardLink(string target, string link)
    {
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd", ["/c", "mklink", "/H", link, target])
            : new ProcessStartInfo("ln", [target, link]);
        start.RedirectStandardOutput = true;
        using var process = Process.Start(start)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }
}