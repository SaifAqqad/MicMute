using MicMute.Platform.Linux.Shell;

namespace MicMute.Platform.Linux.Tests;

public sealed class AppImageMenuEntryTests : IDisposable
{
    private const string AppImage = "/home/you/AppImages/micmute.appimage";

    // As an AppImage manager writes it.
    private const string Entry =
        "[Desktop Entry]\n" +
        "Type=Application\n" +
        "Name=MicMute\n" +
        "Comment=MicMute 2.0.0-beta.9\n" +
        "Icon=/home/you/AppImages/.icons/micmute\n" +
        "TryExec=/home/you/AppImages/micmute.appimage\n" +
        "Exec=env DESKTOPINTEGRATION=1 /home/you/AppImages/micmute.appimage\n" +
        "Categories=AudioVideo;Audio;\n" +
        "X-AppImage-Version=2.0.0-beta.9\n" +
        "X-AppImage-Name=MicMute\n";

    private readonly string _dir = Directory.CreateTempSubdirectory("micmute-menu-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void SetsTheVersionAndTheComment()
    {
        var updated = AppImageMenuEntry.WithVersion(Entry, AppImage, "2.0.0-beta.10");

        Assert.NotNull(updated);
        Assert.Contains("\nX-AppImage-Version=2.0.0-beta.10\n", updated);
        Assert.Contains("\nComment=MicMute 2.0.0-beta.10\n", updated);
        Assert.Equal(Entry.Replace("2.0.0-beta.9", "2.0.0-beta.10", StringComparison.Ordinal), updated);
    }

    [Fact]
    public void LeavesAnEntryWithTheVersionAlreadyAlone() =>
        Assert.Null(AppImageMenuEntry.WithVersion(Entry, AppImage, "2.0.0-beta.9"));

    [Theory]
    [InlineData("/home/you/AppImages/other.appimage")]
    [InlineData("/home/you/AppImages/micmute.app")]
    public void LeavesEntriesOfOtherFilesAlone(string appImage) =>
        Assert.Null(AppImageMenuEntry.WithVersion(Entry, appImage, "2.0.0-beta.10"));

    [Fact]
    public void LeavesAnEntryWithoutAVersionAlone() =>
        Assert.Null(AppImageMenuEntry.WithVersion(Entry.Replace("X-AppImage-Version=2.0.0-beta.9\n", "", StringComparison.Ordinal), AppImage, "2.0.0-beta.10"));

    [Fact]
    public void FindsAQuotedPathAndKeepsWindowsLineEndings()
    {
        var entry = Entry.Replace("TryExec=" + AppImage + "\n", "", StringComparison.Ordinal)
            .Replace("Exec=env DESKTOPINTEGRATION=1 " + AppImage, $"Exec=\"{AppImage}\" %U", StringComparison.Ordinal)
            .Replace("\n", "\r\n", StringComparison.Ordinal);

        var updated = AppImageMenuEntry.WithVersion(entry, AppImage, "2.0.0-beta.10");

        Assert.Equal(entry.Replace("2.0.0-beta.9", "2.0.0-beta.10", StringComparison.Ordinal), updated);
    }

    [Fact]
    public void OnlyTouchesTheDesktopEntrySection()
    {
        var entry = Entry + "[Desktop Action Mute]\nName=Mute 2.0.0-beta.9\nExec=" + AppImage + " mute\nX-AppImage-Version=2.0.0-beta.9\n";

        var updated = AppImageMenuEntry.WithVersion(entry, AppImage, "2.0.0-beta.10");

        Assert.NotNull(updated);
        Assert.EndsWith("[Desktop Action Mute]\nName=Mute 2.0.0-beta.9\nExec=" + AppImage + " mute\nX-AppImage-Version=2.0.0-beta.9\n", updated);
    }

    [Fact]
    public void RewritesOnlyTheMatchingFiles()
    {
        var mine = Path.Combine(_dir, "micmute.desktop");
        var other = Path.Combine(_dir, "other.desktop");
        File.WriteAllText(mine, Entry);
        File.WriteAllText(other, Entry.Replace("micmute.appimage", "other.appimage", StringComparison.Ordinal));

        var changed = AppImageMenuEntry.SyncVersion(AppImage, "2.0.0-beta.10", _dir);

        Assert.Equal(1, changed);
        Assert.Contains("X-AppImage-Version=2.0.0-beta.10", File.ReadAllText(mine));
        Assert.Contains("X-AppImage-Version=2.0.0-beta.9", File.ReadAllText(other));
        Assert.Equal(2, Directory.GetFiles(_dir).Length);
    }
}