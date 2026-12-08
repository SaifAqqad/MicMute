using MicMute.Core.Platform.Feedback;
using MicMute.Integrations.OpenRgb;

namespace MicMute.Integrations.Tests.OpenRgb;

public sealed class OpenRgbLightingTests
{
    private const uint Red = 0x0000FF;
    private const uint Blue = 0xFF0000;

    private static readonly FakeDevice Keyboard = new("Corsair K70 RGB", 5, ("Keys", 4), ("Logo", 2));
    private static readonly FakeDevice Mouse = new("Logitech G502", 6, ("Body", 3));

    private static OpenRgbLighting Connect(FakeOpenRgbServer server) =>
        new("127.0.0.1", server.Port, TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(100));

    [Fact]
    public async Task ColorsEveryDeviceWholeWithoutADeviceList()
    {
        await using var server = new FakeOpenRgbServer(Keyboard, Mouse);
        using var lighting = Connect(server);

        lighting.SetColors([new LightingRequest("#FF0000")]);

        var keyboard = await server.WaitForWriteAsync(w => w.Device == Keyboard.Name);
        var mouse = await server.WaitForWriteAsync(w => w.Device == Mouse.Name);
        Assert.Null(keyboard.Zone);
        Assert.Equal(Enumerable.Repeat(Red, 6), keyboard.Colors);
        Assert.Equal(Enumerable.Repeat(Red, 3), mouse.Colors);
    }

    [Fact]
    public async Task ColorsOnlyTheChosenZones()
    {
        await using var server = new FakeOpenRgbServer(Keyboard, Mouse);
        using var lighting = Connect(server);

        lighting.SetColors([new LightingRequest("#FF0000", [new LightingTarget(Keyboard.Name, ["Logo"])])]);

        var write = await server.WaitForWriteAsync(_ => true);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(Keyboard.Name, write.Device);
        Assert.Equal(1, write.Zone);
        Assert.Equal([Red, Red], write.Colors);
        Assert.Single(server.Writes);
    }

    [Fact]
    public async Task LaterRequestsWinWhereTheyOverlap()
    {
        await using var server = new FakeOpenRgbServer(Keyboard);
        using var lighting = Connect(server);

        lighting.SetColors(
        [
            new LightingRequest("#FF0000"),
            new LightingRequest("#0000FF", [new LightingTarget(Keyboard.Name, ["Logo"])]),
        ]);

        var write = await server.WaitForWriteAsync(_ => true);
        Assert.Equal([Red, Red, Red, Red, Blue, Blue], write.Colors);
    }

    [Fact]
    public async Task ColorsADeviceAgainWhenItComesBack()
    {
        await using var server = new FakeOpenRgbServer(Keyboard);
        using var lighting = Connect(server);
        lighting.SetColors([new LightingRequest("#FF0000", [new LightingTarget(Keyboard.Name), new LightingTarget(Mouse.Name)])]);
        await server.WaitForWriteAsync(w => w.Device == Keyboard.Name);

        await server.SetDevicesAsync(Mouse, Keyboard);

        var mouse = await server.WaitForWriteAsync(w => w.Device == Mouse.Name);
        Assert.Equal(Enumerable.Repeat(Red, 3), mouse.Colors);
    }

    [Fact]
    public async Task NoticesNewDevicesOnServersThatDontAnnounceThem()
    {
        await using var server = new FakeOpenRgbServer(Keyboard) { Announces = false };
        using var lighting = Connect(server);
        lighting.SetColors([new LightingRequest("#FF0000")]);
        await server.WaitForWriteAsync(w => w.Device == Keyboard.Name);

        await server.SetDevicesAsync(Keyboard, Mouse);

        await server.WaitForWriteAsync(w => w.Device == Mouse.Name);
    }

    [Fact]
    public async Task ReconnectsAndColorsAgainAfterOpenRgbRestarts()
    {
        await using var server = new FakeOpenRgbServer(Keyboard);
        using var lighting = Connect(server);
        lighting.SetColors([new LightingRequest("#0000FF")]);
        await server.WaitForWriteAsync(_ => true);

        server.DropClient();
        server.ClearWrites();

        var write = await server.WaitForWriteAsync(_ => true);
        Assert.Equal(Blue, write.Colors[0]);
        Assert.Equal(2, server.Connections);
    }

    [Fact]
    public async Task ListsDevicesWithTheirZones()
    {
        await using var server = new FakeOpenRgbServer(Keyboard, Mouse, Mouse with { Zones = [("Wheel", 1)] });
        using var lighting = Connect(server);

        var devices = await lighting.GetDevicesAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(devices);
        Assert.Equal(2, devices.Count);
        Assert.Equal(Keyboard.Name, devices[0].Name);
        Assert.Equal(LightingDeviceKind.Keyboard, devices[0].Kind);
        Assert.Equal(["Keys", "Logo"], devices[0].Zones);
        Assert.Equal(LightingDeviceKind.Mouse, devices[1].Kind);
        Assert.Equal(["Body", "Wheel"], devices[1].Zones);
    }

    [Fact]
    public async Task ListingWithoutOpenRgbGivesNull()
    {
        var server = new FakeOpenRgbServer();
        var port = server.Port;
        await server.DisposeAsync();
        using var lighting = new OpenRgbLighting("127.0.0.1", port);

        Assert.Null(await lighting.GetDevicesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ReadsControllerZones()
    {
        var controller = OpenRgbController.Parse(3, FakeOpenRgbServer.Describe(Keyboard));

        Assert.Equal(Keyboard.Name, controller.Name);
        Assert.Equal(5, controller.Type);
        Assert.Equal(6, controller.LedCount);
        Assert.Equal([new OpenRgbZone("Keys", 0, 4), new OpenRgbZone("Logo", 4, 2)], controller.Zones);
    }

    [Fact]
    public void FallsBackToTheWholeDeviceForDataItCantRead()
    {
        var data = FakeOpenRgbServer.Describe(Keyboard);

        var controller = OpenRgbController.Parse(0, data[..80]); // ends among the modes

        Assert.Equal(Keyboard.Name, controller.Name);
        Assert.Single(controller.Zones);
    }
}