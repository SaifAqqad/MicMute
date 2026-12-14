using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;

namespace MicMute.Core.Tests.Migration;

/// <summary>Controller hotkeys, controller-linked profiles and the setting that turns controllers off.</summary>
public sealed class GamepadConfigTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("micmute-gamepad-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private AppConfig Load(string fixture)
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "TestData", "v2", fixture), Path.Combine(_dir, "config.json"));
        using var store = new ConfigStore(AppPaths.InDirectory(_dir));
        var result = store.Load();
        Assert.Equal(ConfigLoadStatus.Loaded, result.Status);
        return result.Config;
    }

    [Fact]
    public void ReadsControllerHotkeysAndLinkedControllers()
    {
        var config = Load("gamepad.json");

        Assert.False(config.Hotkeys.Gamepads);
        var hotkey = config.Profiles[0].Microphones[0].MuteHotkey!;
        Assert.True(hotkey.IsGamepad);
        Assert.Equal([Key.GamepadRightShoulder, Key.GamepadSouth], hotkey.Keys);
        Assert.Equal(GamepadLayout.PlayStation, hotkey.Gamepad);
        Assert.Equal("R1 + Cross", hotkey.ToDisplayString());
        Assert.Equal("Back + Start", config.Profiles[1].Microphones[0].MuteHotkey!.ToDisplayString());

        var linked = config.Profiles[1].LinkedGamepads;
        Assert.Equal(2, linked.Count);
        Assert.True(linked[0].IsMatch(new GamepadInfo(1, "Wireless Controller", "054C:0CE6", GamepadLayout.PlayStation)));
        Assert.False(linked[0].IsMatch(new GamepadInfo(2, "DualSense", "054c:0df2", GamepadLayout.PlayStation)));
        Assert.True(linked[1].IsMatch(new GamepadInfo(3, "8bitdo pro 2", null, GamepadLayout.Generic)));
    }

    [Fact]
    public void EarlierConfigsReadControllersWithoutLinkingThem()
    {
        var config = Load("beta.json");

        Assert.True(config.Hotkeys.Gamepads);
        Assert.All(config.Profiles, p => Assert.Empty(p.LinkedGamepads));
    }

    [Fact]
    public void TheLayoutIsOnlyForShowingAHotkey()
    {
        var xbox = new HotkeyDefinition { Keys = [Key.GamepadSouth], Gamepad = GamepadLayout.Xbox };
        var playStation = new HotkeyDefinition { Keys = [Key.GamepadSouth], Gamepad = GamepadLayout.PlayStation };

        Assert.Equal(xbox, playStation);
        Assert.Equal(xbox.GetHashCode(), playStation.GetHashCode());
        Assert.Equal("A", xbox.ToDisplayString());
        Assert.Equal("Cross", playStation.ToDisplayString());
    }

    [Fact]
    public void KeyboardHotkeysDontWriteALayout()
    {
        var config = AppConfig.CreateDefault();
        config.Profiles[0].Microphones[0].MuteHotkey = new HotkeyDefinition { Keys = [Key.Control, Key.KeyM] };

        Assert.DoesNotContain("\"Gamepad\"", ConfigStore.Serialize(config));
    }
}