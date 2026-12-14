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

    // Game controller buttons, named by position so one hotkey works on every brand of controller:
    // South is Xbox A, PlayStation Cross and Nintendo B. See GamepadLabels for each brand's names.
    GamepadSouth, GamepadEast, GamepadWest, GamepadNorth,
    GamepadLeftShoulder, GamepadRightShoulder, GamepadLeftTrigger, GamepadRightTrigger,
    GamepadLeftStick, GamepadRightStick,
    GamepadBack, GamepadStart, GamepadGuide,
    GamepadDpadUp, GamepadDpadDown, GamepadDpadLeft, GamepadDpadRight,
    GamepadTouchpad, GamepadMisc,
    GamepadPaddle1, GamepadPaddle2, GamepadPaddle3, GamepadPaddle4,
}