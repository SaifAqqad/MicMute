using MicMute.Core.Hotkeys;
using MicMute.Platform.Linux.Input;

namespace MicMute.Platform.Linux.Tests;

public class InputBackendTests
{
    [Theory]
    [InlineData("^+m", "CTRL+SHIFT+m")]
    [InlineData("<^F13", "CTRL+F13")]
    [InlineData("#!Space", "ALT+LOGO+space")]
    [InlineData("Numpad0", "KP_0")]
    public void ConvertsHotkeysToPortalTriggers(string ahk, string expected) =>
        Assert.Equal(expected, PortalShortcutsBackend.ToPreferredTrigger(AhkHotkeyParser.Parse(ahk)));

    [Theory]
    [InlineData("RShift")]
    [InlineData("XButton1")]
    [InlineData("Numpad0 & Numpad1")]
    public void HotkeysThePortalCantExpressHaveNoPreferredTrigger(string ahk) =>
        Assert.Null(PortalShortcutsBackend.ToPreferredTrigger(AhkHotkeyParser.Parse(ahk)));

    [Fact]
    public void ShortcutIdsAreStable() =>
        Assert.Equal("micmute-controlleft-keym", PortalShortcutsBackend.ShortcutId(AhkHotkeyParser.Parse("<^m")));

    [Fact]
    public async Task DetectsThePortalWithoutThrowing()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS") is not null, "No session bus");
        _ = await PortalShortcutsBackend.IsAvailableAsync();
    }

    [Fact]
    public void UdevRuleUsesUaccess() =>
        Assert.All(DirectInputPermissions.UdevRule.Split('\n').Where(l => l.StartsWith("SUBSYSTEM") || l.StartsWith("KERNEL")), l => Assert.Contains("uaccess", l));
}
