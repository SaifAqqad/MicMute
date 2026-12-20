using MicMute.Core.Config;

namespace MicMute.Core.Tests.Config;

/// <summary>
/// Where each kind of Windows install keeps its files. The Store build must not move anything for
/// the setup, portable, Scoop or winget installs.
/// </summary>
public sealed class WindowsPathsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("micmute-paths-").FullName;

    private string AppData => Path.Combine(_root, "Roaming");

    private string LocalAppData => Path.Combine(_root, "Local");

    private string ExeDirectory => Directory.CreateDirectory(Path.Combine(_root, "app")).FullName;

    private string PackageData => Path.Combine(_root, "Local", "Packages", "SaifAlaqqad.MicMute_74seyw2pab6k0", "LocalState");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void SetupInstallUsesAppData()
    {
        var paths = AppPaths.ForWindows(AppData, LocalAppData, ExeDirectory, null, null);

        Assert.False(paths.IsPortable);
        Assert.Equal(Path.Combine(AppData, "MicMute", "config.json"), paths.ConfigFile);
        Assert.Equal(Path.Combine(LocalAppData, "MicMute", "state.json"), paths.StateFile);
        Assert.Equal(Path.Combine(LocalAppData, "MicMute", "logs"), paths.LogDirectory);
        Assert.Equal(Path.Combine(LocalAppData, "MicMute"), paths.RuntimeDirectory);
    }

    [Fact]
    public void PortableInstallKeepsEverythingNextToTheExe()
    {
        var exe = ExeDirectory;
        File.WriteAllText(Path.Combine(exe, "config.json"), "{}");

        var paths = AppPaths.ForWindows(AppData, LocalAppData, exe, null, null);

        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(exe, "config.json"), paths.ConfigFile);
        Assert.Equal(Path.Combine(exe, "state.json"), paths.StateFile);
        Assert.Equal(Path.Combine(exe, "logs"), paths.LogDirectory);
    }

    [Fact]
    public void PortableVelopackInstallUsesTheFolderAboveCurrent()
    {
        var install = Directory.CreateDirectory(Path.Combine(_root, "install")).FullName;
        var current = Directory.CreateDirectory(Path.Combine(install, "current")).FullName;
        File.WriteAllText(Path.Combine(install, "Update.exe"), "");
        File.WriteAllText(Path.Combine(install, "portable"), "");

        var paths = AppPaths.ForWindows(AppData, LocalAppData, current, null, null);

        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(install, "config.json"), paths.ConfigFile);
    }

    [Fact]
    public void StoreBuildUsesThePackageFolder()
    {
        var paths = AppPaths.ForWindows(AppData, LocalAppData, ExeDirectory, null, PackageData);

        Assert.False(paths.IsPortable);
        Assert.Equal(Path.Combine(PackageData, "config.json"), paths.ConfigFile);
        Assert.Equal(Path.Combine(PackageData, "state.json"), paths.StateFile);
        Assert.Equal(Path.Combine(PackageData, "logs"), paths.LogDirectory);
        Assert.Equal(PackageData, paths.RuntimeDirectory);
    }

    [Fact]
    public void ConfigOverrideWinsEverywhere()
    {
        var custom = Path.Combine(_root, "custom", "my.json");

        var setup = AppPaths.ForWindows(AppData, LocalAppData, ExeDirectory, custom, null);
        var store = AppPaths.ForWindows(AppData, LocalAppData, ExeDirectory, custom, PackageData);

        Assert.Equal(custom, setup.ConfigFile);
        Assert.Equal(custom, store.ConfigFile);
        Assert.Equal(Path.Combine(LocalAppData, "MicMute", "state.json"), setup.StateFile);
        Assert.Equal(Path.Combine(PackageData, "state.json"), store.StateFile);
    }

    [Fact]
    public void StoreBuildCopiesASetupInstallsSettingsOnce()
    {
        var setup = Directory.CreateDirectory(Path.Combine(AppData, "MicMute")).FullName;
        File.WriteAllText(Path.Combine(setup, "config.json"), "{\"setup\":true}");
        Directory.CreateDirectory(Path.Combine(setup, "sounds"));
        File.WriteAllText(Path.Combine(setup, "sounds", "mute.wav"), "wav");
        var store = AppPaths.ForWindows(AppData, LocalAppData, ExeDirectory, null, PackageData);

        Assert.True(StoreConfigSeed.CopyIfMissing(setup, store));
        File.WriteAllText(store.ConfigFile, "{\"store\":true}");
        Assert.False(StoreConfigSeed.CopyIfMissing(setup, store));

        Assert.Equal("{\"store\":true}", File.ReadAllText(store.ConfigFile));
        Assert.Equal("wav", File.ReadAllText(Path.Combine(PackageData, "sounds", "mute.wav")));
        Assert.Equal("{\"setup\":true}", File.ReadAllText(Path.Combine(setup, "config.json")));
        Assert.True(File.Exists(Path.Combine(setup, "sounds", "mute.wav")));
    }

    [Fact]
    public void StoreBuildStartsFreshWithoutASetupInstall()
    {
        var store = AppPaths.ForWindows(AppData, LocalAppData, ExeDirectory, null, PackageData);

        Assert.False(StoreConfigSeed.CopyIfMissing(Path.Combine(AppData, "MicMute"), store));
        Assert.False(File.Exists(store.ConfigFile));
    }
}