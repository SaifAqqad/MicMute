using MicMute.Core.Hotkeys;

namespace MicMute.Core.Tests.Hotkeys;

public class HotkeyRecorderTests
{
    private static HotkeyDefinition? Build(bool neutral, params Key[] keys) =>
        HotkeyRecorder.TryBuild(keys, new RecorderOptions(NeutralModifiers: neutral), out _);

    [Fact]
    public void IgnoresLeftAndRightClicks()
    {
        Assert.Equal([Key.MouseX1], Build(true, Key.MouseLeft, Key.MouseX1, Key.MouseRight)!.Keys);
        Assert.Null(HotkeyRecorder.TryBuild([Key.MouseLeft], new RecorderOptions(NeutralModifiers: true), out _));
    }

    [Fact]
    public void RecordsModifierAndKey() =>
        Assert.Equal([Key.Control, Key.KeyM], Build(true, Key.ControlLeft, Key.KeyM)!.Keys);

    [Fact]
    public void KeepsSidesWhenNeutralIsOff() =>
        Assert.Equal([Key.ControlLeft, Key.KeyM], Build(false, Key.ControlLeft, Key.KeyM)!.Keys);

    [Fact]
    public void RecordsASingleSidedModifier()
    {
        var hotkey = Build(false, Key.ShiftRight)!;
        Assert.Equal([Key.ShiftRight], hotkey.Keys);
        Assert.Equal(HotkeyTrigger.Press, hotkey.EffectiveTrigger);
    }

    [Fact]
    public void NeutralSingleModifierIsPassthrough()
    {
        var hotkey = Build(true, Key.ShiftRight)!;
        Assert.Equal([Key.Shift], hotkey.Keys);
        Assert.True(hotkey.Passthrough);
    }

    [Fact]
    public void SortsModifiersLikeV1() =>
        Assert.Equal([Key.Control, Key.Alt, Key.Shift, Key.KeyK], Build(true, Key.ShiftLeft, Key.AltLeft, Key.ControlLeft, Key.KeyK)!.Keys);

    [Fact]
    public void TwoKeysMakeACustomCombination()
    {
        var hotkey = Build(true, Key.Numpad0, Key.Numpad1)!;
        Assert.True(hotkey.Combo);
        Assert.Equal([Key.Numpad0, Key.Numpad1], hotkey.Keys);
    }

    [Fact]
    public void ModifierOnlyPairUsesTheLastAsTrigger() =>
        Assert.Equal([Key.ControlLeft, Key.AltLeft], Build(false, Key.AltLeft, Key.ControlLeft)!.Keys);

    [Fact]
    public void MouseButtonsWork() => Assert.Equal([Key.MouseX1], Build(true, Key.MouseX1)!.Keys);

    [Theory]
    [InlineData(new[] { Key.ControlLeft, Key.AltLeft, Key.KeyA, Key.KeyB })]
    [InlineData(new[] { Key.ControlLeft, Key.AltLeft, Key.ShiftLeft })]
    public void RejectsInvalidShapes(Key[] keys)
    {
        Assert.Null(HotkeyRecorder.TryBuild(keys, new RecorderOptions(false), out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void DropsExtraKeysLikeV1() =>
        Assert.Equal([Key.Control, Key.KeyA], Build(true, Key.ControlLeft, Key.KeyA, Key.KeyB)!.Keys);

    [Fact]
    public void RejectsEmptyRecordings() => Assert.Null(HotkeyRecorder.TryBuild([], new RecorderOptions(), out _));
}