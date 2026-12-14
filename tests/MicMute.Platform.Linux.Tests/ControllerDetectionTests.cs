using MicMute.Platform.Linux.Input;

namespace MicMute.Platform.Linux.Tests;

public sealed class ControllerDetectionTests
{
    private const int KeyA = 30, KeySpace = 57, BtnLeft = 0x110, BtnJoystick = 0x120, BtnSouth = 0x130, BtnEast = 0x131;

    private static byte[] Bits(params int[] codes)
    {
        var bits = new byte[(0x2ff / 8) + 1];
        foreach (var code in codes)
        {
            bits[code / 8] |= (byte)(1 << (code % 8));
        }
        return bits;
    }

    [Fact]
    public void AGamepadIsAController() => Assert.True(EvdevGamepadService.IsController(Bits(BtnSouth, BtnEast)));

    [Fact]
    public void AJoystickIsAController() => Assert.True(EvdevGamepadService.IsController(Bits(BtnJoystick)));

    [Fact]
    public void AMouseIsNotAController() => Assert.False(EvdevGamepadService.IsController(Bits(BtnLeft)));

    [Fact]
    public void AVirtualKeyboardWithEveryKeyIsNotAController()
    {
        // MicMute's own virtual keyboard and remappers' declare every code, gamepad buttons included.
        var everything = Enumerable.Range(1, 0x2fe).ToArray();
        Assert.False(EvdevGamepadService.IsController(Bits(everything)));
        Assert.False(EvdevGamepadService.IsController(Bits(KeyA, KeySpace, BtnSouth)));
    }
}