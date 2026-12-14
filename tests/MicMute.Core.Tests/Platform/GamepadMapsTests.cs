using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;

namespace MicMute.Core.Tests.Platform;

public sealed class GamepadMapsTests
{
    [Fact]
    public void EvdevButtonsMapByPosition()
    {
        Assert.Equal(Key.GamepadSouth, GamepadMaps.FromEvdev(0x130));
        Assert.Equal(Key.GamepadWest, GamepadMaps.FromEvdev(0x134));
        Assert.Equal(Key.GamepadRightShoulder, GamepadMaps.FromEvdev(0x137));
        Assert.Equal(Key.GamepadGuide, GamepadMaps.FromEvdev(0x13c));
        Assert.Equal(Key.GamepadDpadUp, GamepadMaps.FromEvdev(0x2c2));
        Assert.Equal(Key.GamepadPaddle1, GamepadMaps.FromEvdev(0x2c4));
        Assert.Equal(Key.GamepadSouth, GamepadMaps.FromEvdev(0x120)); // first plain joystick button
        Assert.Equal(Key.Unknown, GamepadMaps.FromEvdev(30)); // KEY_A
    }

    [Fact]
    public void XInputBitsMapToButtons() =>
        Assert.Equal([Key.GamepadDpadUp, Key.GamepadRightShoulder, Key.GamepadGuide, Key.GamepadSouth], GamepadMaps.FromXInput(0x1601));

    [Fact]
    public void HidButtonsFollowEachBrandsNumbering()
    {
        Assert.Equal(Key.GamepadWest, GamepadMaps.FromHidButton(1, GamepadLayout.PlayStation));
        Assert.Equal(Key.GamepadSouth, GamepadMaps.FromHidButton(2, GamepadLayout.PlayStation));
        Assert.Equal(Key.GamepadNorth, GamepadMaps.FromHidButton(5, GamepadLayout.Xbox));
        Assert.Equal(Key.Unknown, GamepadMaps.FromHidButton(3, GamepadLayout.Xbox));
        Assert.Equal(Key.GamepadSouth, GamepadMaps.FromHidButton(1, GamepadLayout.Nintendo));
    }

    [Fact]
    public void KnownControllersGetTheirNames()
    {
        Assert.Equal("DualSense", GamepadMaps.FriendlyName(0x054c, 0x0ce6, "Wireless Controller"));
        Assert.Equal("8BitDo Pro 2", GamepadMaps.FriendlyName(0x2dc8, 0x6006, " 8BitDo Pro 2 "));
        Assert.Equal("Game controller", GamepadMaps.FriendlyName(0, 0, null));
        Assert.Equal(GamepadLayout.Nintendo, GamepadMaps.LayoutFor(0x057e));
        Assert.Equal("054c:0ce6", GamepadMaps.HardwareId(0x054c, 0x0ce6));
    }

    [Theory]
    [InlineData(0, true, false, false, false)]
    [InlineData(3, false, true, true, false)]
    [InlineData(7, true, false, false, true)]
    [InlineData(8, false, false, false, false)]
    public void HatDirectionsBecomeDpadButtons(int direction, bool up, bool right, bool down, bool left) =>
        Assert.Equal((up, right, down, left), GamepadMaps.HatToDpad(direction));

    [Fact]
    public void ReadsDualShock4UsbReports()
    {
        var report = new byte[64];
        report[0] = 0x01;
        report[5] = 0x20 | 0x02; // Cross, D-pad right
        report[6] = 0x02;        // R1
        report[7] = 0x01;        // PS
        var pressed = new List<Key>();

        Assert.True(PlayStationReports.TryRead(report, dualSense: false, pressed, out var hat));
        Assert.Equal([Key.GamepadSouth, Key.GamepadRightShoulder, Key.GamepadGuide], pressed);
        Assert.Equal(2, hat);
    }

    [Fact]
    public void ReadsDualSenseUsbAndBluetoothReports()
    {
        var usb = new byte[64];
        usb[0] = 0x01;
        usb[8] = 0x80 | 0x08;   // Triangle, centered
        usb[10] = 0x04;         // mute
        var bluetooth = new byte[78];
        bluetooth[0] = 0x31;
        bluetooth[9] = 0x10 | 0x08; // Square
        bluetooth[10] = 0x04;       // L2

        var pressed = new List<Key>();
        Assert.True(PlayStationReports.TryRead(usb, dualSense: true, pressed, out var hat));
        Assert.Equal([Key.GamepadNorth, Key.GamepadMisc], pressed);
        Assert.Equal(8, hat);

        pressed.Clear();
        Assert.True(PlayStationReports.TryRead(bluetooth, dualSense: true, pressed, out _));
        Assert.Equal([Key.GamepadWest, Key.GamepadLeftTrigger], pressed);
    }

    [Fact]
    public void IgnoresReportsItDoesntKnow()
    {
        var pressed = new List<Key>();
        Assert.False(PlayStationReports.TryRead([0x05, 0, 0], dualSense: false, pressed, out _));
        Assert.Empty(pressed);
    }

    [Fact]
    public void StatePassesOnlyChangesAndTriggersUseHysteresis()
    {
        var engine = new HotkeyEngine();
        var raw = new List<string>();
        engine.RawInput += e => raw.Add($"{e.Key}:{(e.IsDown ? "down" : "up")}:{e.Device}");
        var state = new GamepadState(new GamepadInfo(7, "Pad", null, GamepadLayout.Generic), engine);

        state.SetAll([Key.GamepadSouth], GamepadMaps.AllButtons);
        state.SetAll([Key.GamepadSouth], GamepadMaps.AllButtons);
        state.SetAnalog(Key.GamepadRightTrigger, 0.6);
        state.SetAnalog(Key.GamepadRightTrigger, 0.4); // still held
        state.SetAnalog(Key.GamepadRightTrigger, 0.2);
        state.SetHat(4);
        state.SetAll([], GamepadMaps.AllButtons);

        Assert.Equal(
        [
            "GamepadSouth:down:7", "GamepadRightTrigger:down:7", "GamepadRightTrigger:up:7",
            "GamepadDpadDown:down:7", "GamepadSouth:up:7", "GamepadDpadDown:up:7",
        ], raw);
    }
}