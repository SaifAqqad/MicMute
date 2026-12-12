using MicMute.Core.Ipc;

namespace MicMute.Core.Tests.Ipc;

public class CliClientTests
{
    [Fact]
    public void StartsTheExecutableInTheBackground()
    {
        var (file, args) = CliClient.DetachedCommand("/usr/bin/micmute", "/tmp/c.json", isMacOS: false);

        Assert.Equal("/usr/bin/micmute", file);
        Assert.Equal(["--background", "--config", "/tmp/c.json"], args);
    }

    [Fact]
    public void AMacAppIsOpenedAsAnApp()
    {
        var (file, args) = CliClient.DetachedCommand("/Applications/MicMute.app/Contents/MacOS/MicMute", null, isMacOS: true);

        Assert.Equal("/usr/bin/open", file);
        Assert.Equal(["-g", "-a", "/Applications/MicMute.app", "--args", "--background"], args);
    }

    [Fact]
    public void ABareMacExecutableStartsDirectly()
    {
        var (file, args) = CliClient.DetachedCommand("/Users/me/micmute/MicMute", null, isMacOS: true);

        Assert.Equal("/Users/me/micmute/MicMute", file);
        Assert.Equal(["--background"], args);
    }
}