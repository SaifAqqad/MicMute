using MicMute.Core.Hotkeys;

namespace MicMute.Core.Tests.Hotkeys;

public class HotkeyRecorderTests
{
    private static HotkeyDefinition? Build(params Key[] keys) =>
        HotkeyRecorder.TryBuild(keys, new RecorderOptions(), out _);

    [Fact]
    public void IgnoresLeftAndRightClicks()
    {
        Assert.Equal([Key.MouseX1], Build(Key.MouseLeft, Key.MouseX1, Key.MouseRight)!.Keys);
        Assert.Null(HotkeyRecorder.TryBuild([Key.MouseLeft], new RecorderOptions(), out _));
    }

    [Fact]
    public void RecordsModifierAndKey() =>
        Assert.Equal([Key.Control, Key.KeyM], Build(Key.ControlLeft, Key.KeyM)!.Keys);

    [Fact]
    public void ModifiersInACombinationMatchEitherSide() =>
        Assert.Equal([Key.Control, Key.KeyM], Build(Key.ControlRight, Key.KeyM)!.Keys);

    [Fact]
    public void RecordsASingleSidedModifier()
    {
        var hotkey = Build(Key.ShiftRight)!;
        Assert.Equal([Key.ShiftRight], hotkey.Keys);
        Assert.Equal(HotkeyTrigger.Press, hotkey.EffectiveTrigger);
    }

    [Fact]
    public void BothSidesOfOneModifierMakeAPassthroughEitherSideModifier()
    {
        var hotkey = Build(Key.ShiftLeft, Key.ShiftRight)!;
        Assert.Equal([Key.Shift], hotkey.Keys);
        Assert.True(hotkey.Passthrough);
    }

    [Fact]
    public void SortsModifiersLikeV1() =>
        Assert.Equal([Key.Control, Key.Alt, Key.Shift, Key.KeyK], Build(Key.ShiftLeft, Key.AltLeft, Key.ControlLeft, Key.KeyK)!.Keys);

    [Fact]
    public void TwoKeysMakeACustomCombination()
    {
        var hotkey = Build(Key.Numpad0, Key.Numpad1)!;
        Assert.True(hotkey.Combo);
        Assert.Equal([Key.Numpad0, Key.Numpad1], hotkey.Keys);
    }

    [Fact]
    public void ModifierOnlyPairUsesTheLastAsTrigger() =>
        Assert.Equal([Key.Control, Key.Alt], Build(Key.AltLeft, Key.ControlLeft)!.Keys);

    [Fact]
    public void MouseButtonsWork() => Assert.Equal([Key.MouseX1], Build(Key.MouseX1)!.Keys);

    [Theory]
    [InlineData(new[] { Key.ControlLeft, Key.AltLeft, Key.KeyA, Key.KeyB })]
    [InlineData(new[] { Key.ControlLeft, Key.AltLeft, Key.ShiftLeft })]
    public void RejectsInvalidShapes(Key[] keys)
    {
        Assert.Null(HotkeyRecorder.TryBuild(keys, new RecorderOptions(), out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void DropsExtraKeysLikeV1() =>
        Assert.Equal([Key.Control, Key.KeyA], Build(Key.ControlLeft, Key.KeyA, Key.KeyB)!.Keys);

    [Fact]
    public void RejectsEmptyRecordings() => Assert.Null(HotkeyRecorder.TryBuild([], new RecorderOptions(), out _));
}