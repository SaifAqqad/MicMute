using MicMute.Core.Config;
using MicMute.Core.Platform.Feedback;

namespace MicMute.Core.Tests.Platform;

public sealed class LightingRequestTests
{
    [Fact]
    public void WithoutADeviceListEveryDeviceIsCovered()
    {
        var request = new LightingRequest("#FF0000");

        Assert.True(request.Covers("Anything", "Zone"));
        Assert.True(request.Covers("Anything", string.Empty));
    }

    [Fact]
    public void ADeviceFilterMatchesPartOfTheName()
    {
        var request = new LightingRequest("#FF0000", DeviceFilter: "keyboard");

        Assert.True(request.Covers("Corsair Keyboard", "Keys"));
        Assert.False(request.Covers("Logitech G502", "Body"));
    }

    [Fact]
    public void ADeviceListMatchesWholeNamesAndChosenZones()
    {
        var request = new LightingRequest("#FF0000", [new LightingTarget("Corsair K70 RGB", ["Logo"]), new LightingTarget("Logitech G502")]);

        Assert.True(request.Covers("corsair k70 rgb", "logo"));
        Assert.False(request.Covers("Corsair K70 RGB", "Keys"));
        Assert.True(request.Covers("Logitech G502", "Wheel"));
        Assert.False(request.Covers("Corsair K70", "Logo"));
    }

    [Fact]
    public void AnEmptyDeviceListCoversNothing()
    {
        Assert.False(new LightingRequest("#FF0000", []).Covers("Corsair K70 RGB", "Logo"));
    }

    [Fact]
    public void ActionsPickTheirColorAndDevices()
    {
        var action = new OpenRgbActionConfig
        {
            MuteColor = "#FF0000",
            UnmuteColor = "#00FF00",
            Devices = [new OpenRgbDeviceConfig { Name = "Corsair K70 RGB", Zones = ["Logo"] }],
            DeviceFilter = "ignored",
        };

        var muted = action.ToRequest(muted: true);

        Assert.Equal("#FF0000", muted.Color);
        Assert.Equal("#00FF00", action.ToRequest(muted: false).Color);
        Assert.True(muted.Covers("Corsair K70 RGB", "Logo"));
        Assert.False(muted.Covers("Ignored device", "Logo"));
    }
}