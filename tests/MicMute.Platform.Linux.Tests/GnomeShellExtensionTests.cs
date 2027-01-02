using MicMute.Platform.Linux.Gnome;

namespace MicMute.Platform.Linux.Tests;

/// <summary>Isolate the GNOME data folders from the current desktop and other tests.</summary>
[CollectionDefinition(DisableParallelization = true)]
[Collection(typeof(GnomeShellExtensionTests))]
public sealed class GnomeShellExtensionTests
{
    [Fact]
    public void OnlyUserCopiesOptInAndRefreshWithoutChangingShellSettings()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Linux only");
        var root = Directory.CreateTempSubdirectory();
        var home = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        var dirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");
        var flatpak = Environment.GetEnvironmentVariable("FLATPAK_ID");
        try
        {
            var user = Path.Combine(root.FullName, "user");
            var system = Path.Combine(root.FullName, "system");
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", user);
            Environment.SetEnvironmentVariable("XDG_DATA_DIRS", system);
            Environment.SetEnvironmentVariable("FLATPAK_ID", null);
            var relative = Path.Combine("gnome-shell", "extensions", GnomeShellExtension.Uuid);
            var package = Directory.CreateDirectory(Path.Combine(system, relative)).FullName;
            var metadata = Path.Combine(package, "metadata.json");
            File.WriteAllText(metadata, "package");
            Assert.True(GnomeShellExtension.IsInstalled);
            Assert.False(GnomeShellExtension.CanManageUpdates);

            var folder = Directory.CreateDirectory(Path.Combine(user, relative)).FullName;
            var local = Path.Combine(folder, "metadata.json");
            File.WriteAllText(local, "manual");
            GnomeShellExtension.RefreshLocalInstall();
            Assert.Equal("manual", File.ReadAllText(local));
            Assert.True(GnomeShellExtension.CanManageUpdates);
            Assert.False(GnomeShellExtension.ManagesUpdates);

            Assert.True(GnomeShellExtension.EnableUpdates());
            Assert.True(GnomeShellExtension.ManagesUpdates);
            Assert.False(GnomeShellExtension.EnableUpdates());
            var bundled = File.ReadAllText(local);
            Assert.Contains("version-name", bundled);
            File.WriteAllText(local, "old");
            GnomeShellExtension.RefreshLocalInstall();
            Assert.Equal(bundled, File.ReadAllText(local));
            Assert.Equal("package", File.ReadAllText(metadata));
        }
        finally
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", home);
            Environment.SetEnvironmentVariable("XDG_DATA_DIRS", dirs);
            Environment.SetEnvironmentVariable("FLATPAK_ID", flatpak);
            root.Delete(recursive: true);
        }
    }
}
