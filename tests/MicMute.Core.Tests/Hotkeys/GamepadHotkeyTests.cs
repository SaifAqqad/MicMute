using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;

namespace MicMute.Core.Tests.Hotkeys;

public sealed class GamepadHotkeyTests
{
    private readonly HotkeyEngine _engine = new();
    private readonly List<string> _events = [];

    private void Bind(string name, params Key[] keys) =>
        _engine.Register(new HotkeyDefinition { Keys = [.. keys], Passthrough = true }, (kind, _) => _events.Add($"{name}:{kind}"));

    private InputResult Down(Key key, int device = 1) => _engine.Process(new InputEvent(key, true, Device: device));

    private InputResult Up(Key key, int device = 1) => _engine.Process(new InputEvent(key, false, Device: device));

    [Fact]
    public void ChordFiresWhenTheLastButtonGoesDownInAnyOrder()
    {
        Bind("chord", Key.GamepadRightShoulder, Key.GamepadSouth);

        Down(Key.GamepadSouth);
        Assert.Empty(_events);
        Down(Key.GamepadRightShoulder);
        Assert.Equal(["chord:Pressed"], _events);
        Up(Key.GamepadSouth);
        Assert.Equal(["chord:Pressed", "chord:Released"], _events);
        Up(Key.GamepadRightShoulder);
        Assert.Equal(2, _events.Count);
    }

    [Fact]
    public void TheLargestCompletedChordWins()
    {
        Bind("cross", Key.GamepadSouth);
        Bind("r1+cross", Key.GamepadRightShoulder, Key.GamepadSouth);

        Down(Key.GamepadRightShoulder);
        Down(Key.GamepadSouth);
        Up(Key.GamepadSouth);
        Up(Key.GamepadRightShoulder);
        Down(Key.GamepadSouth);

        Assert.Equal(["r1+cross:Pressed", "r1+cross:Released", "cross:Pressed"], _events);
    }

    [Fact]
    public void OtherHeldButtonsDontStopAChord()
    {
        Bind("chord", Key.GamepadLeftShoulder, Key.GamepadNorth);

        Down(Key.GamepadLeftTrigger); // aiming
        Down(Key.GamepadLeftShoulder);
        Down(Key.GamepadNorth);

        Assert.Equal(["chord:Pressed"], _events);
    }

    [Fact]
    public void AChordNeedsOneControllerToHoldEveryButton()
    {
        Bind("chord", Key.GamepadRightShoulder, Key.GamepadSouth);

        Down(Key.GamepadRightShoulder, device: 1);
        Down(Key.GamepadSouth, device: 2);

        Assert.Empty(_events);
    }

    [Fact]
    public void AMirroredControllerFiresOnceAndReleasesWithTheLast()
    {
        Bind("ptt", Key.GamepadLeftShoulder);

        Down(Key.GamepadLeftShoulder, device: 1);
        Down(Key.GamepadLeftShoulder, device: 2); // Steam Input's copy
        Up(Key.GamepadLeftShoulder, device: 1);
        Assert.Equal(["ptt:Pressed"], _events);
        Up(Key.GamepadLeftShoulder, device: 2);
        Assert.Equal(["ptt:Pressed", "ptt:Released"], _events);
    }

    [Fact]
    public void DisconnectingReleasesHeldChords()
    {
        Bind("ptt", Key.GamepadLeftShoulder);

        Down(Key.GamepadLeftShoulder);
        _engine.ReleaseDevice(1);

        Assert.Equal(["ptt:Pressed", "ptt:Released"], _events);
        Assert.Empty(_engine.HeldButtons(1));
    }

    [Fact]
    public void ControllerButtonsAlwaysPassAndPausingStopsChords()
    {
        Bind("chord", Key.GamepadSouth);
        _engine.Paused = true;

        Assert.False(Down(Key.GamepadSouth).Suppress);
        Assert.Empty(_events);
    }

    [Fact]
    public void RecordingTracksHeldButtonsWithoutFiring()
    {
        Bind("chord", Key.GamepadRightShoulder, Key.GamepadSouth);
        var raw = new List<Key>();
        _engine.RawInput += e => raw.Add(e.Key);
        _engine.Recording = true;
        Down(Key.GamepadRightShoulder);
        _engine.Recording = false;
        Down(Key.GamepadSouth);

        Assert.Equal([Key.GamepadRightShoulder, Key.GamepadSouth], raw);
        Assert.Equal(["chord:Pressed"], _events);
    }

    [Fact]
    public void KeyboardKeysDontMatchControllerHotkeys()
    {
        Bind("chord", Key.GamepadSouth);
        _engine.Process(new InputEvent(Key.KeyA, true));

        Assert.Empty(_events);
    }

    [Fact]
    public void RecorderBuildsAChordInHoldThenTapOrder()
    {
        var hotkey = HotkeyRecorder.TryBuild([Key.GamepadSouth, Key.GamepadRightShoulder], new RecorderOptions(Gamepad: GamepadLayout.PlayStation), out var error)!;

        Assert.Null(error);
        Assert.Equal([Key.GamepadRightShoulder, Key.GamepadSouth], hotkey.Keys);
        Assert.True(hotkey.Passthrough);
        Assert.False(hotkey.Wildcard);
        Assert.Equal(GamepadLayout.PlayStation, hotkey.Gamepad);
        Assert.Equal("R1 + Cross", hotkey.ToDisplayString());
    }

    [Fact]
    public void RecorderKeepsAtMostFourButtons()
    {
        var hotkey = HotkeyRecorder.TryBuild(
            [Key.GamepadLeftShoulder, Key.GamepadRightShoulder, Key.GamepadLeftTrigger, Key.GamepadRightTrigger, Key.GamepadSouth],
            new RecorderOptions(), out _)!;

        Assert.Equal(HotkeyRecorder.MaxGamepadButtons, hotkey.Keys.Count);
    }

    [Fact]
    public void RecorderRefusesMixingKeysAndButtons()
    {
        Assert.Null(HotkeyRecorder.TryBuild([Key.ControlLeft, Key.GamepadSouth], new RecorderOptions(), out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void OptionsDontChangeAControllerHotkey()
    {
        var hotkey = new HotkeyDefinition { Keys = [Key.GamepadSouth], Passthrough = true };

        Assert.Equal(hotkey, HotkeyRecorder.WithOptions(hotkey, passthrough: false, wildcard: true));
    }

    [Fact]
    public void BrandsNameTheSamePositionDifferently()
    {
        Assert.Equal("A", GamepadLabels.Label(Key.GamepadSouth, GamepadLayout.Xbox));
        Assert.Equal("Cross", GamepadLabels.Label(Key.GamepadSouth, GamepadLayout.PlayStation));
        Assert.Equal("B", GamepadLabels.Label(Key.GamepadSouth, GamepadLayout.Nintendo));
        Assert.Equal("ZR", GamepadLabels.Label(Key.GamepadRightTrigger, GamepadLayout.Nintendo));
        Assert.Equal("Start", GamepadLabels.Label(Key.GamepadStart, GamepadLayout.Generic));
    }

    [Fact]
    public void EveryButtonHasALabelInEveryLayout()
    {
        foreach (var layout in Enum.GetValues<GamepadLayout>())
        {
            foreach (var key in GamepadMaps.AllButtons)
            {
                Assert.DoesNotContain("Gamepad", GamepadLabels.Label(key, layout), StringComparison.Ordinal);
            }
        }
    }
}