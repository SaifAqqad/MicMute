namespace MicMute.Core.Hotkeys;

/// <summary>
/// Platform-neutral physical key identifiers. Names follow the W3C UI Events
/// <c>KeyboardEvent.code</c> values, plus mouse buttons, wheel directions and
/// neutral (side-less) modifiers that are only valid inside hotkey definitions.
/// </summary>
public enum Key
{
    Unknown = 0,

    // Letters
    KeyA, KeyB, KeyC, KeyD, KeyE, KeyF, KeyG, KeyH, KeyI, KeyJ, KeyK, KeyL, KeyM,
    KeyN, KeyO, KeyP, KeyQ, KeyR, KeyS, KeyT, KeyU, KeyV, KeyW, KeyX, KeyY, KeyZ,

    // Digit row
    Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9,

    // Function keys
    F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
    F13, F14, F15, F16, F17, F18, F19, F20, F21, F22, F23, F24,

    // Main block
    Enter, Escape, Backspace, Tab, Space,
    Minus, Equal, BracketLeft, BracketRight, Backslash, Semicolon, Quote, Backquote,
    Comma, Period, Slash, IntlBackslash, IntlRo, IntlYen, CapsLock,

    // Control pad and arrows
    PrintScreen, ScrollLock, Pause, Insert, Home, PageUp, Delete, End, PageDown,
    ArrowRight, ArrowLeft, ArrowDown, ArrowUp, ContextMenu,

    // Numpad
    NumLock, NumpadDivide, NumpadMultiply, NumpadSubtract, NumpadAdd, NumpadEnter, NumpadDecimal,
    Numpad0, Numpad1, Numpad2, Numpad3, Numpad4, Numpad5, Numpad6, Numpad7, Numpad8, Numpad9,

    // Side-specific modifiers (physical keys)
    ShiftLeft, ShiftRight, ControlLeft, ControlRight, AltLeft, AltRight, MetaLeft, MetaRight,

    // Neutral modifiers (hotkey definitions only: match either side)
    Shift, Control, Alt, Meta,

    // Media / browser / launch keys
    AudioVolumeMute, AudioVolumeDown, AudioVolumeUp,
    MediaTrackNext, MediaTrackPrevious, MediaStop, MediaPlayPause,
    BrowserBack, BrowserForward, BrowserRefresh, BrowserStop, BrowserSearch, BrowserFavorites, BrowserHome,
    LaunchMail, LaunchMediaPlayer, LaunchApp1, LaunchApp2,

    // IME / international
    Convert, NonConvert, KanaMode, Lang1, Lang2,

    // Mouse buttons
    MouseLeft, MouseRight, MouseMiddle, MouseX1, MouseX2,

    // Mouse wheel (no key-up event)
    WheelUp, WheelDown, WheelLeft, WheelRight,
}

/// <summary>Modifier families used for matching neutral modifiers.</summary>
public enum ModifierFamily
{
    None,
    Shift,
    Control,
    Alt,
    Meta,
}

public static class KeyInfo
{
    public static ModifierFamily FamilyOf(Key key) => key switch
    {
        Key.ShiftLeft or Key.ShiftRight or Key.Shift => ModifierFamily.Shift,
        Key.ControlLeft or Key.ControlRight or Key.Control => ModifierFamily.Control,
        Key.AltLeft or Key.AltRight or Key.Alt => ModifierFamily.Alt,
        Key.MetaLeft or Key.MetaRight or Key.Meta => ModifierFamily.Meta,
        _ => ModifierFamily.None,
    };

    public static bool IsModifier(Key key) => FamilyOf(key) != ModifierFamily.None;

    public static bool IsNeutralModifier(Key key) => key is Key.Shift or Key.Control or Key.Alt or Key.Meta;

    public static bool IsMouseButton(Key key) => key is >= Key.MouseLeft and <= Key.MouseX2;

    public static bool IsWheel(Key key) => key is >= Key.WheelUp and <= Key.WheelRight;

    /// <summary>Returns the neutral modifier for a sided modifier (or the key itself).</summary>
    public static Key ToNeutral(Key key) => FamilyOf(key) switch
    {
        ModifierFamily.Shift => Key.Shift,
        ModifierFamily.Control => Key.Control,
        ModifierFamily.Alt => Key.Alt,
        ModifierFamily.Meta => Key.Meta,
        _ => key,
    };

    /// <summary>True when a physical key satisfies a (possibly neutral) definition key.</summary>
    public static bool Satisfies(Key physical, Key definition)
    {
        if (physical == definition)
            return true;
        return IsNeutralModifier(definition) && FamilyOf(physical) == FamilyOf(definition);
    }

    /// <summary>Sort order used by v1's recorder: Ctrl, Alt, Shift, Win, then everything else.</summary>
    public static int RecorderOrder(Key key) => FamilyOf(key) switch
    {
        ModifierFamily.Control => 1,
        ModifierFamily.Alt => 2,
        ModifierFamily.Shift => 3,
        ModifierFamily.Meta => 4,
        _ => 5,
    };

    /// <summary>Human-readable name, e.g. "Right Shift", "Ctrl", "R", "Mouse 4".</summary>
    public static string DisplayName(Key key, KeyDisplayStyle style = KeyDisplayStyle.Default)
    {
        var mac = style == KeyDisplayStyle.MacOS;
        return key switch
        {
            >= Key.KeyA and <= Key.KeyZ => ((char)('A' + (key - Key.KeyA))).ToString(),
            >= Key.Digit0 and <= Key.Digit9 => ((char)('0' + (key - Key.Digit0))).ToString(),
            >= Key.F1 and <= Key.F24 => "F" + (key - Key.F1 + 1),
            >= Key.Numpad0 and <= Key.Numpad9 => "Numpad " + (key - Key.Numpad0),
            Key.ShiftLeft => "Left Shift",
            Key.ShiftRight => "Right Shift",
            Key.ControlLeft => mac ? "Left Control" : "Left Ctrl",
            Key.ControlRight => mac ? "Right Control" : "Right Ctrl",
            Key.AltLeft => mac ? "Left Option" : "Left Alt",
            Key.AltRight => mac ? "Right Option" : "Right Alt",
            Key.MetaLeft => mac ? "Left Command" : style == KeyDisplayStyle.Linux ? "Left Super" : "Left Win",
            Key.MetaRight => mac ? "Right Command" : style == KeyDisplayStyle.Linux ? "Right Super" : "Right Win",
            Key.Shift => "Shift",
            Key.Control => mac ? "Control" : "Ctrl",
            Key.Alt => mac ? "Option" : "Alt",
            Key.Meta => mac ? "Command" : style == KeyDisplayStyle.Linux ? "Super" : "Win",
            Key.MouseLeft => "Left Click",
            Key.MouseRight => "Right Click",
            Key.MouseMiddle => "Middle Click",
            Key.MouseX1 => "Mouse 4",
            Key.MouseX2 => "Mouse 5",
            Key.WheelUp => "Wheel Up",
            Key.WheelDown => "Wheel Down",
            Key.WheelLeft => "Wheel Left",
            Key.WheelRight => "Wheel Right",
            Key.Backquote => "`",
            Key.Minus => "-",
            Key.Equal => "=",
            Key.BracketLeft => "[",
            Key.BracketRight => "]",
            Key.Backslash => "\\",
            Key.Semicolon => ";",
            Key.Quote => "'",
            Key.Comma => ",",
            Key.Period => ".",
            Key.Slash => "/",
            Key.ArrowUp => "Up",
            Key.ArrowDown => "Down",
            Key.ArrowLeft => "Left",
            Key.ArrowRight => "Right",
            Key.PageUp => "Page Up",
            Key.PageDown => "Page Down",
            Key.PrintScreen => "Print Screen",
            Key.ScrollLock => "Scroll Lock",
            Key.CapsLock => "Caps Lock",
            Key.NumLock => "Num Lock",
            Key.ContextMenu => "Menu",
            Key.NumpadDivide => "Numpad /",
            Key.NumpadMultiply => "Numpad *",
            Key.NumpadSubtract => "Numpad -",
            Key.NumpadAdd => "Numpad +",
            Key.NumpadEnter => "Numpad Enter",
            Key.NumpadDecimal => "Numpad .",
            Key.AudioVolumeMute => "Volume Mute",
            Key.AudioVolumeDown => "Volume Down",
            Key.AudioVolumeUp => "Volume Up",
            Key.MediaTrackNext => "Next Track",
            Key.MediaTrackPrevious => "Previous Track",
            Key.MediaStop => "Media Stop",
            Key.MediaPlayPause => "Play/Pause",
            _ => key.ToString(),
        };
    }
}

public enum KeyDisplayStyle
{
    Default,
    MacOS,
    Linux,
}
