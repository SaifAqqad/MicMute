using MicMute.Core.Hotkeys;

namespace MicMute.Core.Tests.Hotkeys;

public class AhkHotkeyParserTests
{
    public static TheoryData<string, Key[], bool, bool, bool> Corpus => new()
    {
        // hotkey,                keys,                                                   passthrough, wildcard, combo
        { "~*<^R",                [Key.ControlLeft, Key.KeyR],                            true,  true,  false },
        { "*RShift",              [Key.ShiftRight],                                       false, true,  false },
        { "VKa1",                 [Key.ShiftRight],                                       false, false, false },
        { "~*VKa1",               [Key.ShiftRight],                                       true,  true,  false },
        { "~VK10",                [Key.Shift],                                            true,  false, false },
        { "<^VKa4",               [Key.ControlLeft, Key.AltLeft],                         false, false, false },
        { "*^F",                  [Key.Control, Key.KeyF],                                false, true,  false },
        { "^D",                   [Key.Control, Key.KeyD],                                false, false, false },
        { "VK5",                  [Key.MouseX1],                                          false, false, false },
        { "~*VK6",                [Key.MouseX2],                                          true,  true,  false },
        { "XButton1",             [Key.MouseX1],                                          false, false, false },
        { "Numpad0 & Numpad1",    [Key.Numpad0, Key.Numpad1],                             false, false, true  },
        { "VK41 & VK42",          [Key.KeyA, Key.KeyB],                                   false, false, true  },
        { "~*<^VKa4 & VKa0",      [Key.ControlLeft, Key.AltLeft, Key.ShiftLeft],          true,  true,  true  },
        { "+!^#a",                [Key.Control, Key.Alt, Key.Shift, Key.Meta, Key.KeyA],  false, false, false },
        { "<^>!VK52",             [Key.ControlLeft, Key.AltRight, Key.KeyR],              false, false, false },
        { "SC02A",                [Key.ShiftLeft],                                        false, false, false },
        { "SC145",                [Key.NumLock],                                          false, false, false },
        { "VK52SC013",            [Key.KeyR],                                             false, false, false },
        { "$>+F12",               [Key.ShiftRight, Key.F12],                              false, false, false },
        { "~^VKc0",               [Key.Control, Key.Backquote],                           true,  false, false },
        { "Insert",               [Key.Insert],                                           false, false, false },
        { "*~LWin",               [Key.MetaLeft],                                         true,  true,  false },
        { "CapsLock",             [Key.CapsLock],                                         false, false, false },
        { "^`",                   [Key.Control, Key.Backquote],                           false, false, false },
    };

    [Theory]
    [MemberData(nameof(Corpus))]
    public void ParsesV1Hotkeys(string hotkey, Key[] keys, bool passthrough, bool wildcard, bool combo)
    {
        var definition = AhkHotkeyParser.Parse(hotkey);

        Assert.Equal(keys, definition.Keys);
        Assert.Equal(passthrough, definition.Passthrough);
        Assert.Equal(wildcard, definition.Wildcard);
        Assert.Equal(combo, definition.Combo);
        Assert.Equal(hotkey, definition.Legacy);
    }

    [Theory]
    [InlineData("F13 UP", HotkeyTrigger.Release)]
    [InlineData("F13 up", HotkeyTrigger.Release)]
    [InlineData("F13", HotkeyTrigger.Press)]
    public void ParsesUpSuffix(string hotkey, HotkeyTrigger trigger)
    {
        var definition = AhkHotkeyParser.Parse(hotkey);
        Assert.Equal([Key.F13], definition.Keys);
        Assert.Equal(trigger, definition.Trigger);
    }

    [Theory]
    [InlineData("Shift", HotkeyTrigger.Release)]    // neutral modifier-only fires on release
    [InlineData("VK10", HotkeyTrigger.Release)]
    [InlineData("~Shift", HotkeyTrigger.Press)]     // ...unless it has the tilde prefix
    [InlineData("RShift", HotkeyTrigger.Press)]     // sided modifiers fire on press
    [InlineData("^R", HotkeyTrigger.Press)]
    public void ModifierOnlyHotkeysFollowAhkTriggerRules(string hotkey, HotkeyTrigger expected)
    {
        Assert.Equal(expected, AhkHotkeyParser.Parse(hotkey).EffectiveTrigger);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("FooBar")]
    [InlineData("^")]
    [InlineData("VKzz")]
    [InlineData("a & ")]
    [InlineData("a & a")]
    public void RejectsInvalidHotkeys(string hotkey)
    {
        Assert.False(AhkHotkeyParser.TryParse(hotkey, out _, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void UsesLayoutMapperForLetterVirtualKeys()
    {
        // On AZERTY, the key recorded as VK_A ("VK41") is physically where QWERTY has Q.
        Key Azerty(int vk) => vk == 0x41 ? Key.KeyQ : Key.Unknown;

        Assert.Equal([Key.Control, Key.KeyQ], AhkHotkeyParser.Parse("^VK41", Azerty).Keys);
    }

    [Fact]
    public void LayoutMapperIsNotUsedForModifiersOrMouseButtons()
    {
        Key Broken(int vk) => Key.KeyZ;

        Assert.Equal([Key.ShiftRight], AhkHotkeyParser.Parse("VKa1", Broken).Keys);
        Assert.Equal([Key.MouseX1], AhkHotkeyParser.Parse("VK5", Broken).Keys);
    }

    [Fact]
    public void DisplayStringIsReadable()
    {
        Assert.Equal("Left Ctrl + R", AhkHotkeyParser.Parse("~*<^R").ToDisplayString());
        Assert.Equal("Right Shift", AhkHotkeyParser.Parse("VKa1").ToDisplayString());
        Assert.Equal("Command + R", AhkHotkeyParser.Parse("#r").ToDisplayString(KeyDisplayStyle.MacOS));
    }
}
