using MicMute.Core.Hotkeys;

namespace MicMute.Core.Tests.Hotkeys;

public class HotkeyEngineTests
{
    private readonly HotkeyEngine _engine = new();
    private readonly List<string> _events = [];

    private void Bind(string ahk, string name) =>
        _engine.Register(AhkHotkeyParser.Parse(ahk), (kind, _) => _events.Add($"{name}:{kind}"));

    private InputResult Down(Key key, bool repeat = false) => _engine.Process(new InputEvent(key, true, repeat));

    private InputResult Up(Key key) => _engine.Process(new InputEvent(key, false));

    private void Tap(Key key)
    {
        Down(key);
        Up(key);
    }

    [Fact]
    public void FiresAndSuppressesAStandardHotkey()
    {
        Bind("^R", "toggle");

        Assert.False(Down(Key.ControlLeft).Suppress);
        Assert.True(Down(Key.KeyR).Suppress);
        Assert.True(Up(Key.KeyR).Suppress);
        Assert.False(Up(Key.ControlLeft).Suppress);

        Assert.Equal(["toggle:Pressed", "toggle:Released"], _events);
    }

    [Fact]
    public void NonWildcardRejectsExtraModifiers()
    {
        Bind("^R", "toggle");

        Down(Key.ControlLeft);
        Down(Key.ShiftLeft);
        Assert.False(Down(Key.KeyR).Suppress);

        Assert.Empty(_events);
    }

    [Fact]
    public void WildcardAllowsExtraModifiers()
    {
        Bind("*^R", "toggle");

        Down(Key.ControlRight);
        Down(Key.ShiftLeft);
        Down(Key.KeyR);

        Assert.Equal(["toggle:Pressed"], _events);
    }

    [Fact]
    public void SidedModifiersRequireTheRightSide()
    {
        Bind("<^R", "left");

        Down(Key.ControlRight);
        Tap(Key.KeyR);
        Up(Key.ControlRight);
        Assert.Empty(_events);

        Down(Key.ControlLeft);
        Tap(Key.KeyR);
        Assert.Equal(["left:Pressed", "left:Released"], _events);
    }

    [Fact]
    public void NeutralModifiersMatchEitherSide()
    {
        Bind("^R", "toggle");

        Down(Key.ControlRight);
        Tap(Key.KeyR);

        Assert.Equal(["toggle:Pressed", "toggle:Released"], _events);
    }

    [Fact]
    public void SidedModifierAloneFiresOnPressAndReleasesForPushToTalk()
    {
        Bind("*RShift", "ptt");

        Assert.True(Down(Key.ShiftRight).Suppress);
        Assert.Equal(["ptt:Pressed"], _events);
        Assert.True(Down(Key.ShiftRight, repeat: true).Suppress);
        Assert.True(Up(Key.ShiftRight).Suppress);
        Assert.Equal(["ptt:Pressed", "ptt:Released"], _events);

        // Left Shift is untouched.
        Assert.False(Down(Key.ShiftLeft).Suppress);
    }

    [Fact]
    public void NeutralModifierAloneFiresOnReleaseOnlyWhenPressedAlone()
    {
        Bind("VK10", "shift"); // recorded "Shift" with neutral modifiers

        Assert.False(Down(Key.ShiftLeft).Suppress); // Shift keeps working
        Assert.Empty(_events);
        Assert.False(Up(Key.ShiftLeft).Suppress);
        Assert.Equal(["shift:Pressed", "shift:Released"], _events);

        _events.Clear();
        Down(Key.ShiftRight);
        Tap(Key.KeyA);         // Shift+A types "A" and cancels the hotkey
        Up(Key.ShiftRight);
        Assert.Empty(_events);
    }

    [Fact]
    public void NeutralModifierWithTildeFiresOnPress()
    {
        Bind("~Shift", "shift");

        Assert.False(Down(Key.ShiftLeft).Suppress);
        Assert.Equal(["shift:Pressed"], _events);
    }

    [Fact]
    public void CustomCombinationUsesAPrefixKey()
    {
        Bind("Numpad0 & Numpad1", "combo");

        Assert.False(Down(Key.Numpad1).Suppress); // no prefix held
        Up(Key.Numpad1);
        Assert.Empty(_events);

        Assert.True(Down(Key.Numpad0).Suppress);  // prefix loses its native function
        Assert.True(Down(Key.Numpad1).Suppress);
        Assert.Equal(["combo:Pressed"], _events);
        Up(Key.Numpad1);
        Assert.True(Up(Key.Numpad0).Suppress);
        Assert.Equal(["combo:Pressed", "combo:Released"], _events);
    }

    [Fact]
    public void PrefixKeyOwnHotkeyFiresOnReleaseWhenComboUnused()
    {
        Bind("Numpad0 & Numpad1", "combo");
        Bind("Numpad0", "alone");

        Tap(Key.Numpad0);
        Assert.Equal(["alone:Pressed", "alone:Released"], _events);

        _events.Clear();
        Down(Key.Numpad0);
        Tap(Key.Numpad1);
        Up(Key.Numpad0);
        Assert.Equal(["combo:Pressed", "combo:Released"], _events);
    }

    [Fact]
    public void PassthroughFiresWithoutSuppressing()
    {
        Bind("~*<^R", "toggle");

        Down(Key.ControlLeft);
        Assert.False(Down(Key.KeyR).Suppress);
        Assert.Equal(["toggle:Pressed"], _events);
    }

    [Fact]
    public void AutoRepeatDoesNotFireAgain()
    {
        Bind("F13", "toggle");

        Down(Key.F13);
        Assert.True(Down(Key.F13, repeat: true).Suppress);
        Assert.True(Down(Key.F13, repeat: true).Suppress);
        Up(Key.F13);

        Assert.Equal(["toggle:Pressed", "toggle:Released"], _events);
    }

    [Fact]
    public void SharedHotkeyFiresEveryRegistration()
    {
        var definition = AhkHotkeyParser.Parse("^M");
        _engine.Register(definition, (k, _) => _events.Add($"a:{k}"));
        _engine.Register(AhkHotkeyParser.Parse("^M"), (k, _) => _events.Add($"b:{k}"));

        Down(Key.ControlLeft);
        Down(Key.KeyM);

        Assert.Equal(2, _engine.CountRegistrations(definition));
        Assert.Equal(["a:Pressed", "b:Pressed"], _events);
    }

    [Fact]
    public void MostSpecificHotkeyWins()
    {
        Bind("*R", "any");
        Bind("^R", "ctrl");

        Down(Key.ControlLeft);
        Down(Key.KeyR);
        Up(Key.KeyR);
        Up(Key.ControlLeft);
        Tap(Key.KeyR);

        Assert.Equal(["ctrl:Pressed", "ctrl:Released", "any:Pressed", "any:Released"], _events);
    }

    [Fact]
    public void KeyUpHotkeysFireOnRelease()
    {
        Bind("F13 UP", "up");

        Assert.True(Down(Key.F13).Suppress);
        Assert.Empty(_events);
        Assert.True(Up(Key.F13).Suppress);
        Assert.Equal(["up:Pressed", "up:Released"], _events);
    }

    [Fact]
    public void SendsMenuMaskAfterSuppressedAltHotkey()
    {
        Bind("!R", "alt");

        Down(Key.AltLeft);
        Down(Key.KeyR);
        Up(Key.KeyR);
        Assert.True(Up(Key.AltLeft).SendMenuMask);
    }

    [Fact]
    public void NoMenuMaskForPassthroughOrNormalAltUse()
    {
        Bind("~!R", "alt");

        Down(Key.AltLeft);
        Tap(Key.KeyR);
        Assert.False(Up(Key.AltLeft).SendMenuMask);

        Down(Key.AltLeft);
        Tap(Key.Tab);
        Assert.False(Up(Key.AltLeft).SendMenuMask);
    }

    [Fact]
    public void ModifierAsTriggerFollowsPressOrder()
    {
        Bind("<^VKa4", "ctrlalt"); // recorder output for Left Ctrl + Left Alt

        Down(Key.ControlLeft);
        Down(Key.AltLeft);
        Assert.Equal(["ctrlalt:Pressed"], _events);
        Up(Key.AltLeft);
        Up(Key.ControlLeft);

        _events.Clear();
        Down(Key.AltLeft);
        Down(Key.ControlLeft);
        Assert.Empty(_events);
    }

    [Fact]
    public void MouseButtonsAndWheelWork()
    {
        Bind("XButton1", "x1");
        Bind("WheelUp", "wheel");

        Assert.True(Down(Key.MouseX1).Suppress);
        Up(Key.MouseX1);
        Assert.True(Down(Key.WheelUp).Suppress);

        Assert.Equal(["x1:Pressed", "x1:Released", "wheel:Pressed", "wheel:Released"], _events);
    }

    [Fact]
    public void PausingReleasesActiveHotkeysAndPassesInput()
    {
        Bind("F13", "ptt");

        Down(Key.F13);
        _engine.Paused = true;
        Assert.Equal(["ptt:Pressed", "ptt:Released"], _events);

        Up(Key.F13);
        Assert.False(Down(Key.F13).Suppress);
        Assert.Equal(2, _events.Count);
    }

    [Fact]
    public void IgnoresInjectedEvents()
    {
        Bind("F13", "toggle");

        Assert.False(_engine.Process(new InputEvent(Key.F13, true, IsInjected: true)).Suppress);
        Assert.Empty(_events);
    }

    [Fact]
    public void DisposingUnregisters()
    {
        var registration = _engine.Register(AhkHotkeyParser.Parse("F13"), (k, _) => _events.Add(k.ToString()));
        registration.Dispose();

        Assert.False(Down(Key.F13).Suppress);
        Assert.Empty(_events);
        Assert.Equal(0, _engine.RegistrationCount);
    }

    [Fact]
    public void RecordingSuppressesKeysAndReportsRawInput()
    {
        Bind("F13", "toggle");
        var raw = new List<Key>();
        _engine.RawInput += e => raw.Add(e.Key);
        _engine.Recording = true;

        Assert.True(Down(Key.F13).Suppress);
        Assert.False(Down(Key.MouseLeft).Suppress); // clicking "Stop" must still work
        Assert.True(Down(Key.MouseX2).Suppress);

        Assert.Empty(_events);
        Assert.Equal([Key.F13, Key.MouseLeft, Key.MouseX2], raw);
    }

    [Fact]
    public void CallbacksGoThroughTheDispatcher()
    {
        var queued = new List<Action>();
        var engine = new HotkeyEngine(queued.Add);
        engine.Register(AhkHotkeyParser.Parse("F13"), (k, _) => _events.Add(k.ToString()));

        engine.Process(new InputEvent(Key.F13, true));
        Assert.Empty(_events);
        Assert.Single(queued);

        queued[0]();
        Assert.Equal(["Pressed"], _events);
    }
}
