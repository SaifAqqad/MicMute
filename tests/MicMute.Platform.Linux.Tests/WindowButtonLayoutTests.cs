using MicMute.Platform.Linux.Desktop;

namespace MicMute.Platform.Linux.Tests;

public class WindowButtonLayoutTests
{
    [Fact]
    public void ReadsButtonsOnTheRight()
    {
        var layout = WindowButtonLayout.Parse("appmenu:minimize,maximize,close");
        Assert.Empty(layout.Left);
        Assert.Equal([WindowButton.Minimize, WindowButton.Maximize, WindowButton.Close], layout.Right);
    }

    [Fact]
    public void ReadsButtonsOnBothSides()
    {
        var layout = WindowButtonLayout.Parse("close,minimize:icon,maximize");
        Assert.Equal([WindowButton.Close, WindowButton.Minimize], layout.Left);
        Assert.Equal([WindowButton.Maximize], layout.Right);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void FallsBackToACloseButton(string? value) =>
        Assert.Equal([WindowButton.Close], WindowButtonLayout.Parse(value).Right);

    [Fact]
    public void LayoutWithoutColonPutsButtonsOnTheLeft()
    {
        var layout = WindowButtonLayout.Parse("close,spacer,close");
        Assert.Equal([WindowButton.Close], layout.Left);
        Assert.Empty(layout.Right);
    }
}