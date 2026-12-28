using MicMute.Core.Config;
using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Tests.Config;

public class ScreenPositionUpgradeTests
{
    private static readonly DisplayIdentity Left = new("edid:DEL-41B0-AAA@UID1", "DELL U2720Q", "Generic PnP Monitor_AAA");
    private static readonly DisplayIdentity Right = new("edid:DEL-41B0-BBB@UID2", "DELL U2720Q", "Generic PnP Monitor_BBB");
    private static readonly DisplayIdentity Laptop = new("edid:LGD-0555@UID3", "Built-in", "Generic PnP Monitor_0");

    [Fact]
    public void ASingleMatchGetsTheFullId()
    {
        var config = Config("DELL U2720Q", "Built-in");
        Assert.True(ScreenPositionUpgrade.Apply(config, [Laptop, Left]));
        Assert.Equal([Left.Id, Laptop.Id], Ids(config));
        Assert.Equal((0.1, 0.2), (config.Profiles[0].Overlay.Positions[0].X, config.Profiles[0].Overlay.Positions[0].Y));
        Assert.Equal(Left.Id, config.Profiles[0].Osd.Position!.DisplayId);

        Assert.False(ScreenPositionUpgrade.Apply(config, [Laptop, Left, Right]));
        Assert.Equal([Left.Id, Laptop.Id], Ids(config));
    }

    [Fact]
    public void DisplaysOfTheSameModelEachGetACopy()
    {
        var config = Config("DELL U2720Q");
        Assert.True(ScreenPositionUpgrade.Apply(config, [Left, Right]));
        Assert.Equal([Left.Id, Right.Id], Ids(config));
        Assert.All(config.Profiles[0].Overlay.Positions, p => Assert.Equal((0.1, 0.2), (p.X, p.Y)));

        // Older versions always showed the pop-up on the primary display.
        Assert.Null(config.Profiles[0].Osd.Position!.DisplayId);
        Assert.Equal(0.1, config.Profiles[0].Osd.Position!.X);
    }

    [Fact]
    public void ADisplayWithItsOwnPositionKeepsIt()
    {
        var config = Config("DELL U2720Q", Left.Id);
        Assert.True(ScreenPositionUpgrade.Apply(config, [Left, Right]));
        Assert.Equal([Right.Id, Left.Id], Ids(config));
    }

    [Fact]
    public void ImportedIdsKeepTheirSerial()
    {
        var config = Config("Generic PnP Monitor_BBB", "edid:DEL-41B0-AAA");
        Assert.True(ScreenPositionUpgrade.Apply(config, [Left, Right]));
        Assert.Equal([Right.Id, Left.Id], Ids(config));
    }

    [Theory]
    [InlineData("DELL U2720Q")] // not connected yet
    [InlineData("Built-in_1234")] // 1.x's ID of another unit
    [InlineData("edid:LGD-0555@UID9")] // current, on another port
    [InlineData(null)]
    public void LeavesTheRestAlone(string? id)
    {
        var config = Config(id);
        Assert.False(ScreenPositionUpgrade.Apply(config, [Laptop]));
        Assert.Equal([id], Ids(config));
    }

    [Fact]
    public void UpgradesEveryProfile()
    {
        var config = Config("Built-in");
        config.Profiles.Add(Config("Built-in").Profiles[0]);
        Assert.True(ScreenPositionUpgrade.Apply(config, [Laptop]));
        Assert.All(config.Profiles, p => Assert.Equal(Laptop.Id, p.Overlay.Positions[0].DisplayId));
    }

    private static AppConfig Config(params string?[] ids)
    {
        var config = AppConfig.CreateDefault();
        config.Profiles[0].Overlay.Positions = [.. ids.Select(id => new ScreenPosition { DisplayId = id, X = 0.1, Y = 0.2 })];
        config.Profiles[0].Osd.Position = new ScreenPosition { DisplayId = ids[0], X = 0.1, Y = 0.2 };
        return config;
    }

    private static IEnumerable<string?> Ids(AppConfig config) => config.Profiles[0].Overlay.Positions.Select(p => p.DisplayId);
}