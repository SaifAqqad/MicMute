using MicMute.Core.Hotkeys;

namespace MicMute.Core.Tests.Hotkeys;

public class KeyMapsTests
{
    [Theory]
    [InlineData(30, Key.KeyA)]      // KEY_A
    [InlineData(54, Key.ShiftRight)] // KEY_RIGHTSHIFT
    [InlineData(42, Key.ShiftLeft)]
    [InlineData(97, Key.ControlRight)]
    [InlineData(100, Key.AltRight)]
    [InlineData(125, Key.MetaLeft)]
    [InlineData(69, Key.NumLock)]
    [InlineData(119, Key.Pause)]
    [InlineData(183, Key.F13)]
    [InlineData(0x113, Key.MouseX1)] // BTN_SIDE
    [InlineData(0x114, Key.MouseX2)] // BTN_EXTRA
    public void MapsEvdevCodes(int code, Key key) => Assert.Equal(key, KeyMaps.FromEvdev(code));

    [Theory]
    [InlineData(0x3C, Key.ShiftRight)]
    [InlineData(0x36, Key.MetaRight)]
    [InlineData(0x0F, Key.KeyR)]
    [InlineData(0x7A, Key.F1)]
    public void MapsMacKeyCodes(int code, Key key) => Assert.Equal(key, KeyMaps.FromMacKeyCode(code));

    [Theory]
    [InlineData(0xA1, Key.ShiftRight)]
    [InlineData(0x52, Key.KeyR)]
    [InlineData(0x05, Key.MouseX1)]
    [InlineData(0x87, Key.F24)]
    public void MapsWindowsVirtualKeys(int vk, Key key) => Assert.Equal(key, KeyMaps.FromWindowsVirtualKey(vk));

    [Fact]
    public void EvdevRoundTripsForEveryMappedKey()
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            var code = KeyMaps.ToEvdev(key);
            if (code != 0)
            {
                Assert.Equal(key, KeyMaps.FromEvdev(code));
            }
        }
    }

    [Fact]
    public void X11KeycodesAreEvdevPlusEight() => Assert.Equal(Key.KeyA, KeyMaps.FromX11KeyCode(38));
}