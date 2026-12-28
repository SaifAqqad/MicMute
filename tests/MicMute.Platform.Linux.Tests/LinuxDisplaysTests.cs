using MicMute.Platform.Linux.Shell;

namespace MicMute.Platform.Linux.Tests;

public sealed class LinuxDisplaysTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("micmute-drm").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void FollowsAMonitorToAnotherConnector()
    {
        Connect("card1-DP-1", serial: 1234);
        var before = LinuxDisplays.Identify("DP-1", _root);
        Assert.Equal("edid:DEL-41B0-1234@DP-1", before.Id);
        Assert.Equal("DP-1", before.Name);

        Connect("card1-DP-1", serial: null);
        Connect("card1-DP-5", serial: 1234);
        Assert.Equal("edid:DEL-41B0-1234@DP-5", LinuxDisplays.Identify("DP-5", _root).Id);
        Assert.Equal("DP-1", LinuxDisplays.Identify("DP-1", _root).Id);
        Assert.Equal(["edid:DEL-41B0-1234@DP-5"], LinuxDisplays.All(_root).Select(d => d.Id));
    }

    [Fact]
    public void DoesNotMixUpConnectors()
    {
        Connect("card1-eDP-1", serial: 1);
        Connect("card1-DP-1", serial: 22);
        Connect("card1-DP-10", serial: 33);
        Connect("card1-HDMI-A-1", serial: 44);
        Assert.Equal("edid:DEL-41B0@eDP-1", LinuxDisplays.Identify("eDP-1", _root).Id);
        Assert.Equal("edid:DEL-41B0-22@DP-1", LinuxDisplays.Identify("DP-1", _root).Id);
        Assert.Equal("edid:DEL-41B0-44@HDMI-A-1", LinuxDisplays.Identify("HDMI-1", _root).Id);
    }

    [Fact]
    public void GoesByTheConnectorWhenItCannotTell()
    {
        Connect("card0-DP-1", serial: 22);
        Connect("card1-DP-1", serial: 33);
        Assert.Equal("DP-1", LinuxDisplays.Identify("DP-1", _root).Id);
        Assert.Empty(LinuxDisplays.All(_root));
        Assert.Equal("WL-1", LinuxDisplays.Identify("WL-1", _root).Id);
        Assert.Equal("DP-1", LinuxDisplays.Identify("DP-1", Path.Combine(_root, "missing")).Id);
    }

    private void Connect(string connector, uint? serial)
    {
        var edid = new byte[serial is null ? 0 : 128];
        if (serial is { } value)
        {
            (edid[8], edid[9], edid[10], edid[11]) = (0x10, 0xAC, 0xB0, 0x41);
            BitConverter.TryWriteBytes(edid.AsSpan(12), value);
        }

        var directory = Directory.CreateDirectory(Path.Combine(_root, connector)).FullName;
        File.WriteAllBytes(Path.Combine(directory, "edid"), edid);
    }
}