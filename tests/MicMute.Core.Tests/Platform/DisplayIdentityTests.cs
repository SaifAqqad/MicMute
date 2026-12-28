using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Tests.Platform;

public class DisplayIdentityTests
{
    private static readonly DisplayIdentity Left = new("edid:DEL-41B0-AAA@UID1", "DELL U2720Q", "Generic PnP Monitor_AAA");
    private static readonly DisplayIdentity Right = new("edid:DEL-41B0-BBB@UID2", "DELL U2720Q", "Generic PnP Monitor_BBB");

    [Fact]
    public void TellsDisplaysOfTheSameModelApartInAnyOrder()
    {
        Assert.Same(Right, DisplayIdentity.Find(Right.Id, [Right.Id], [Left, Right]));
        Assert.Same(Right, DisplayIdentity.Find(Right.Id, [Right.Id], [Right, Left]));
        Assert.Null(DisplayIdentity.Find(Right.Id, [Right.Id], [Left]));
    }

    [Fact]
    public void TellsDisplaysWithoutASerialApartByPort()
    {
        var a = new DisplayIdentity("edid:RHT-1234@UID1", "QEMU Monitor");
        var b = new DisplayIdentity("edid:RHT-1234@UID2", "QEMU Monitor");
        Assert.Same(b, DisplayIdentity.Find(b.Id, [b.Id, a.Id], [a, b]));

        // Only one is connected, and it has a position of its own.
        Assert.Null(DisplayIdentity.Find(b.Id, [b.Id, a.Id], [a]));
    }

    [Fact]
    public void FollowsAMonitorToAnotherPort()
    {
        var moved = Right with { Id = "edid:DEL-41B0-BBB@UID9" };
        Assert.Same(moved, DisplayIdentity.Find(Right.Id, [Right.Id], [Left, moved]));
    }

    [Fact]
    public void ADockThatChangesEveryPortDoesNotSwapMonitors()
    {
        var left = Left with { Id = "edid:DEL-41B0-AAA@UID7" };
        var right = Right with { Id = "edid:DEL-41B0-BBB@UID8" };
        string[] saved = [Right.Id, Left.Id];
        Assert.Null(DisplayIdentity.Find(Right.Id, saved, [])); // undocked
        Assert.Same(right, DisplayIdentity.Find(Right.Id, saved, [left, right]));
        Assert.Same(left, DisplayIdentity.Find(Left.Id, saved, [left, right]));
    }

    [Fact]
    public void UnderstandsIdsFromOlderVersions()
    {
        Assert.Same(Right, DisplayIdentity.Find("Generic PnP Monitor_BBB", ["Generic PnP Monitor_BBB"], [Left, Right]));
        Assert.Same(Right, DisplayIdentity.Find("edid:DEL-41B0-BBB", ["edid:DEL-41B0-BBB"], [Left, Right]));
        Assert.Same(Left, DisplayIdentity.Find("DELL U2720Q", ["DELL U2720Q"], [Left, Right]));
        Assert.Same(Left, DisplayIdentity.Find("DELL U2720Q_123", ["DELL U2720Q_123"], [Left, Right]));
    }

    [Fact]
    public void AnOldNameDoesNotTakeADisplayWithItsOwnPosition() =>
        Assert.Same(Right, DisplayIdentity.Find("DELL U2720Q", ["DELL U2720Q", Left.Id], [Left, Right]));

    [Fact]
    public void ANewPositionReplacesOnlyThisDisplaysOldOnes()
    {
        Assert.True(Right.Replaces(null));
        Assert.True(Right.Replaces(Right.Id));
        Assert.True(Right.Replaces("DELL U2720Q"));
        Assert.True(Right.Replaces("edid:DEL-41B0-BBB"));
        Assert.False(Right.Replaces(Left.Id));
        Assert.False(Right.Replaces("edid:DEL-41B0-BBB@UID9"));
    }

    [Fact]
    public void ReadsTheSerialFromTheEdid()
    {
        var edid = new byte[128];
        (edid[8], edid[9], edid[10], edid[11]) = (0x10, 0xAC, 0xB0, 0x41);
        BitConverter.TryWriteBytes(edid.AsSpan(12), 0x01010101);
        Assert.Equal(("DEL-41B0", null), (MonitorEdid.Parse(edid)!.Model, MonitorEdid.Parse(edid)!.Serial));

        edid[75] = 0xFF;
        "ABC1234\n     "u8.CopyTo(edid.AsSpan(77));
        Assert.Equal("ABC1234", MonitorEdid.Parse(edid)!.Serial);
        Assert.Null(MonitorEdid.Parse([1, 2, 3]));
    }

    [Fact]
    public void ReadsTheSameIdentityFromNumbers()
    {
        Assert.Equal("edid:DEL-41B0-1234@A", MonitorEdid.FromNumbers(0x10AC, 0x41B0, 1234).Identify("A", null).Id);
        Assert.Equal("edid:DEL-41B0@A", MonitorEdid.FromNumbers(0x10AC, 0x41B0, 0).Identify("A", null).Id);
        Assert.Equal("edid:0000-0001@A", MonitorEdid.FromNumbers(0, 1, 0).Identify("A", null).Id);
    }

    [Fact]
    public void AConnectorIsNotTakenForAnotherThatStartsTheSame() =>
        Assert.Null(DisplayIdentity.Find("DP-10", ["DP-10"], [new DisplayIdentity("edid:DEL-41B0-1234@DP-1", "DP-1")]));
}