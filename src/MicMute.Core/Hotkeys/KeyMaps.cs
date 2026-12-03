using System.Collections.Frozen;

namespace MicMute.Core.Hotkeys;

/// <summary>
/// Translation tables between native key codes and <see cref="Key"/>. Platform backends and the
/// v1 migration share these so behavior is identical and unit-testable on any OS.
/// </summary>
public static class KeyMaps
{
    // ---------------------------------------------------------------- Windows virtual-key codes (US layout)

    private static readonly FrozenDictionary<int, Key> WindowsVirtualKeys = BuildWindowsVk();
    private static readonly FrozenDictionary<Key, int> WindowsVirtualKeysReverse =
        WindowsVirtualKeys.GroupBy(p => p.Value).ToFrozenDictionary(g => g.Key, g => g.First().Key);

    private static FrozenDictionary<int, Key> BuildWindowsVk()
    {
        var map = new Dictionary<int, Key>
        {
            [0x01] = Key.MouseLeft, [0x02] = Key.MouseRight, [0x04] = Key.MouseMiddle,
            [0x05] = Key.MouseX1, [0x06] = Key.MouseX2,
            [0x08] = Key.Backspace, [0x09] = Key.Tab, [0x0D] = Key.Enter,
            [0x10] = Key.Shift, [0x11] = Key.Control, [0x12] = Key.Alt,
            [0x13] = Key.Pause, [0x14] = Key.CapsLock, [0x15] = Key.KanaMode,
            [0x1B] = Key.Escape, [0x1C] = Key.Convert, [0x1D] = Key.NonConvert, [0x20] = Key.Space,
            [0x21] = Key.PageUp, [0x22] = Key.PageDown, [0x23] = Key.End, [0x24] = Key.Home,
            [0x25] = Key.ArrowLeft, [0x26] = Key.ArrowUp, [0x27] = Key.ArrowRight, [0x28] = Key.ArrowDown,
            [0x2C] = Key.PrintScreen, [0x2D] = Key.Insert, [0x2E] = Key.Delete,
            [0x5B] = Key.MetaLeft, [0x5C] = Key.MetaRight, [0x5D] = Key.ContextMenu,
            [0x6A] = Key.NumpadMultiply, [0x6B] = Key.NumpadAdd, [0x6D] = Key.NumpadSubtract,
            [0x6E] = Key.NumpadDecimal, [0x6F] = Key.NumpadDivide,
            [0x90] = Key.NumLock, [0x91] = Key.ScrollLock,
            [0xA0] = Key.ShiftLeft, [0xA1] = Key.ShiftRight, [0xA2] = Key.ControlLeft,
            [0xA3] = Key.ControlRight, [0xA4] = Key.AltLeft, [0xA5] = Key.AltRight,
            [0xA6] = Key.BrowserBack, [0xA7] = Key.BrowserForward, [0xA8] = Key.BrowserRefresh,
            [0xA9] = Key.BrowserStop, [0xAA] = Key.BrowserSearch, [0xAB] = Key.BrowserFavorites,
            [0xAC] = Key.BrowserHome, [0xAD] = Key.AudioVolumeMute, [0xAE] = Key.AudioVolumeDown,
            [0xAF] = Key.AudioVolumeUp, [0xB0] = Key.MediaTrackNext, [0xB1] = Key.MediaTrackPrevious,
            [0xB2] = Key.MediaStop, [0xB3] = Key.MediaPlayPause, [0xB4] = Key.LaunchMail,
            [0xB5] = Key.LaunchMediaPlayer, [0xB6] = Key.LaunchApp1, [0xB7] = Key.LaunchApp2,
            [0xBA] = Key.Semicolon, [0xBB] = Key.Equal, [0xBC] = Key.Comma, [0xBD] = Key.Minus,
            [0xBE] = Key.Period, [0xBF] = Key.Slash, [0xC0] = Key.Backquote,
            [0xDB] = Key.BracketLeft, [0xDC] = Key.Backslash, [0xDD] = Key.BracketRight,
            [0xDE] = Key.Quote, [0xE2] = Key.IntlBackslash,
        };
        for (var i = 0; i < 26; i++)
        {
            map[0x41 + i] = Key.KeyA + i;
        }

        for (var i = 0; i < 10; i++)
        {
            map[0x30 + i] = Key.Digit0 + i;
            map[0x60 + i] = Key.Numpad0 + i;
        }
        for (var i = 0; i < 24; i++)
        {
            map[0x70 + i] = Key.F1 + i;
        }

        return map.ToFrozenDictionary();
    }

    public static Key FromWindowsVirtualKey(int vk) => WindowsVirtualKeys.GetValueOrDefault(vk, Key.Unknown);

    public static int ToWindowsVirtualKey(Key key) => WindowsVirtualKeysReverse.GetValueOrDefault(key, 0);

    // ---------------------------------------------------------------- Scan codes (set 1, as used by Windows/AHK "SCxxx")

    private static readonly FrozenDictionary<int, Key> ScanCodes = BuildScanCodes();
    private static readonly FrozenDictionary<Key, int> ScanCodesReverse =
        ScanCodes.GroupBy(p => p.Value).ToFrozenDictionary(g => g.Key, g => g.First().Key);

    private static FrozenDictionary<int, Key> BuildScanCodes()
    {
        var map = new Dictionary<int, Key>
        {
            [0x01] = Key.Escape,
            [0x02] = Key.Digit1, [0x03] = Key.Digit2, [0x04] = Key.Digit3, [0x05] = Key.Digit4,
            [0x06] = Key.Digit5, [0x07] = Key.Digit6, [0x08] = Key.Digit7, [0x09] = Key.Digit8,
            [0x0A] = Key.Digit9, [0x0B] = Key.Digit0, [0x0C] = Key.Minus, [0x0D] = Key.Equal,
            [0x0E] = Key.Backspace, [0x0F] = Key.Tab,
            [0x10] = Key.KeyQ, [0x11] = Key.KeyW, [0x12] = Key.KeyE, [0x13] = Key.KeyR, [0x14] = Key.KeyT,
            [0x15] = Key.KeyY, [0x16] = Key.KeyU, [0x17] = Key.KeyI, [0x18] = Key.KeyO, [0x19] = Key.KeyP,
            [0x1A] = Key.BracketLeft, [0x1B] = Key.BracketRight, [0x1C] = Key.Enter, [0x1D] = Key.ControlLeft,
            [0x1E] = Key.KeyA, [0x1F] = Key.KeyS, [0x20] = Key.KeyD, [0x21] = Key.KeyF, [0x22] = Key.KeyG,
            [0x23] = Key.KeyH, [0x24] = Key.KeyJ, [0x25] = Key.KeyK, [0x26] = Key.KeyL,
            [0x27] = Key.Semicolon, [0x28] = Key.Quote, [0x29] = Key.Backquote, [0x2A] = Key.ShiftLeft,
            [0x2B] = Key.Backslash,
            [0x2C] = Key.KeyZ, [0x2D] = Key.KeyX, [0x2E] = Key.KeyC, [0x2F] = Key.KeyV, [0x30] = Key.KeyB,
            [0x31] = Key.KeyN, [0x32] = Key.KeyM, [0x33] = Key.Comma, [0x34] = Key.Period, [0x35] = Key.Slash,
            [0x36] = Key.ShiftRight, [0x37] = Key.NumpadMultiply, [0x38] = Key.AltLeft, [0x39] = Key.Space,
            [0x3A] = Key.CapsLock,
            [0x3B] = Key.F1, [0x3C] = Key.F2, [0x3D] = Key.F3, [0x3E] = Key.F4, [0x3F] = Key.F5,
            [0x40] = Key.F6, [0x41] = Key.F7, [0x42] = Key.F8, [0x43] = Key.F9, [0x44] = Key.F10,
            [0x45] = Key.Pause, [0x46] = Key.ScrollLock,
            [0x47] = Key.Numpad7, [0x48] = Key.Numpad8, [0x49] = Key.Numpad9, [0x4A] = Key.NumpadSubtract,
            [0x4B] = Key.Numpad4, [0x4C] = Key.Numpad5, [0x4D] = Key.Numpad6, [0x4E] = Key.NumpadAdd,
            [0x4F] = Key.Numpad1, [0x50] = Key.Numpad2, [0x51] = Key.Numpad3, [0x52] = Key.Numpad0,
            [0x53] = Key.NumpadDecimal, [0x56] = Key.IntlBackslash, [0x57] = Key.F11, [0x58] = Key.F12,
            [0x64] = Key.F13, [0x65] = Key.F14, [0x66] = Key.F15, [0x67] = Key.F16, [0x68] = Key.F17,
            [0x69] = Key.F18, [0x6A] = Key.F19, [0x6B] = Key.F20, [0x6C] = Key.F21, [0x6D] = Key.F22,
            [0x6E] = Key.F23, [0x70] = Key.KanaMode, [0x73] = Key.IntlRo, [0x76] = Key.F24,
            [0x79] = Key.Convert, [0x7B] = Key.NonConvert, [0x7D] = Key.IntlYen,
            // Extended (E0-prefixed) keys use 0x100 | code, matching AHK's "SC1xx" notation.
            [0x110] = Key.MediaTrackPrevious, [0x119] = Key.MediaTrackNext,
            [0x11C] = Key.NumpadEnter, [0x11D] = Key.ControlRight,
            [0x120] = Key.AudioVolumeMute, [0x122] = Key.MediaPlayPause, [0x124] = Key.MediaStop,
            [0x12E] = Key.AudioVolumeDown, [0x130] = Key.AudioVolumeUp, [0x132] = Key.BrowserHome,
            [0x135] = Key.NumpadDivide, [0x137] = Key.PrintScreen, [0x138] = Key.AltRight,
            [0x145] = Key.NumLock, [0x147] = Key.Home, [0x148] = Key.ArrowUp, [0x149] = Key.PageUp,
            [0x14B] = Key.ArrowLeft, [0x14D] = Key.ArrowRight, [0x14F] = Key.End, [0x150] = Key.ArrowDown,
            [0x151] = Key.PageDown, [0x152] = Key.Insert, [0x153] = Key.Delete,
            [0x15B] = Key.MetaLeft, [0x15C] = Key.MetaRight, [0x15D] = Key.ContextMenu,
            [0x165] = Key.BrowserSearch, [0x166] = Key.BrowserFavorites, [0x167] = Key.BrowserRefresh,
            [0x168] = Key.BrowserStop, [0x169] = Key.BrowserForward, [0x16A] = Key.BrowserBack,
            [0x16B] = Key.LaunchApp1, [0x16C] = Key.LaunchMail, [0x16D] = Key.LaunchMediaPlayer,
        };
        return map.ToFrozenDictionary();
    }

    /// <summary>Maps a set-1 scan code (0x100 bit = extended/E0) to a key.</summary>
    public static Key FromScanCode(int scanCode) => ScanCodes.GetValueOrDefault(scanCode, Key.Unknown);

    public static int ToScanCode(Key key) => ScanCodesReverse.GetValueOrDefault(key, 0);

    // ---------------------------------------------------------------- Linux evdev (input-event-codes.h)

    private static readonly FrozenDictionary<int, Key> EvdevCodes = BuildEvdev();
    private static readonly FrozenDictionary<Key, int> EvdevCodesReverse =
        EvdevCodes.GroupBy(p => p.Value).ToFrozenDictionary(g => g.Key, g => g.First().Key);

    private static FrozenDictionary<int, Key> BuildEvdev()
    {
        var map = new Dictionary<int, Key>();
        // KEY_ESC(1) .. KEY_F10(68) share the PC/AT scan code layout.
        foreach (var (sc, key) in ScanCodes)
        {
            if (sc is >= 0x01 and <= 0x58)
            {
                map[sc] = key;
            }
        }
        map[69] = Key.NumLock; // KEY_NUMLOCK (set-1 0x45 is Pause in AHK's notation)
        map[86] = Key.IntlBackslash; // KEY_102ND
        map[87] = Key.F11;
        map[88] = Key.F12;
        map[89] = Key.IntlRo; // KEY_RO
        map[92] = Key.Convert; // KEY_HENKAN
        map[93] = Key.KanaMode; // KEY_KATAKANAHIRAGANA
        map[94] = Key.NonConvert; // KEY_MUHENKAN
        map[96] = Key.NumpadEnter;
        map[97] = Key.ControlRight;
        map[98] = Key.NumpadDivide;
        map[99] = Key.PrintScreen; // KEY_SYSRQ
        map[100] = Key.AltRight;
        map[102] = Key.Home;
        map[103] = Key.ArrowUp;
        map[104] = Key.PageUp;
        map[105] = Key.ArrowLeft;
        map[106] = Key.ArrowRight;
        map[107] = Key.End;
        map[108] = Key.ArrowDown;
        map[109] = Key.PageDown;
        map[110] = Key.Insert;
        map[111] = Key.Delete;
        map[113] = Key.AudioVolumeMute;
        map[114] = Key.AudioVolumeDown;
        map[115] = Key.AudioVolumeUp;
        map[119] = Key.Pause;
        map[121] = Key.NumpadDecimal; // KEY_KPCOMMA (closest)
        map[122] = Key.Lang1; // KEY_HANGEUL
        map[123] = Key.Lang2; // KEY_HANJA
        map[124] = Key.IntlYen;
        map[125] = Key.MetaLeft;
        map[126] = Key.MetaRight;
        map[127] = Key.ContextMenu; // KEY_COMPOSE
        map[155] = Key.LaunchMail;
        map[158] = Key.BrowserBack;
        map[159] = Key.BrowserForward;
        map[163] = Key.MediaTrackNext;
        map[164] = Key.MediaPlayPause;
        map[165] = Key.MediaTrackPrevious;
        map[166] = Key.MediaStop;
        map[172] = Key.BrowserHome;
        map[173] = Key.BrowserRefresh;
        map[183] = Key.F13; map[184] = Key.F14; map[185] = Key.F15; map[186] = Key.F16;
        map[187] = Key.F17; map[188] = Key.F18; map[189] = Key.F19; map[190] = Key.F20;
        map[191] = Key.F21; map[192] = Key.F22; map[193] = Key.F23; map[194] = Key.F24;
        map[217] = Key.BrowserSearch;
        map[226] = Key.LaunchMediaPlayer; // KEY_MEDIA
        // Mouse buttons: BTN_LEFT(0x110) .. BTN_EXTRA(0x114). BTN_SIDE = back (X1), BTN_EXTRA = forward (X2).
        map[0x110] = Key.MouseLeft;
        map[0x111] = Key.MouseRight;
        map[0x112] = Key.MouseMiddle;
        map[0x113] = Key.MouseX1;
        map[0x114] = Key.MouseX2;
        map[0x115] = Key.MouseX2; // BTN_FORWARD
        map[0x116] = Key.MouseX1; // BTN_BACK
        return map.ToFrozenDictionary();
    }

    public static Key FromEvdev(int code) => EvdevCodes.GetValueOrDefault(code, Key.Unknown);

    public static int ToEvdev(Key key) => EvdevCodesReverse.GetValueOrDefault(key, 0);

    /// <summary>X11 keycodes are evdev codes offset by 8 (xkb "evdev" rules).</summary>
    public static Key FromX11KeyCode(int keycode) => FromEvdev(keycode - 8);

    public static int ToX11KeyCode(Key key) => ToEvdev(key) is var code and > 0 ? code + 8 : 0;

    // ---------------------------------------------------------------- macOS virtual key codes (HIToolbox kVK_*)

    private static readonly FrozenDictionary<int, Key> MacKeyCodes = new Dictionary<int, Key>
    {
        [0x00] = Key.KeyA, [0x01] = Key.KeyS, [0x02] = Key.KeyD, [0x03] = Key.KeyF, [0x04] = Key.KeyH,
        [0x05] = Key.KeyG, [0x06] = Key.KeyZ, [0x07] = Key.KeyX, [0x08] = Key.KeyC, [0x09] = Key.KeyV,
        [0x0A] = Key.IntlBackslash, [0x0B] = Key.KeyB, [0x0C] = Key.KeyQ, [0x0D] = Key.KeyW, [0x0E] = Key.KeyE,
        [0x0F] = Key.KeyR, [0x10] = Key.KeyY, [0x11] = Key.KeyT, [0x12] = Key.Digit1, [0x13] = Key.Digit2,
        [0x14] = Key.Digit3, [0x15] = Key.Digit4, [0x16] = Key.Digit6, [0x17] = Key.Digit5, [0x18] = Key.Equal,
        [0x19] = Key.Digit9, [0x1A] = Key.Digit7, [0x1B] = Key.Minus, [0x1C] = Key.Digit8, [0x1D] = Key.Digit0,
        [0x1E] = Key.BracketRight, [0x1F] = Key.KeyO, [0x20] = Key.KeyU, [0x21] = Key.BracketLeft,
        [0x22] = Key.KeyI, [0x23] = Key.KeyP, [0x24] = Key.Enter, [0x25] = Key.KeyL, [0x26] = Key.KeyJ,
        [0x27] = Key.Quote, [0x28] = Key.KeyK, [0x29] = Key.Semicolon, [0x2A] = Key.Backslash,
        [0x2B] = Key.Comma, [0x2C] = Key.Slash, [0x2D] = Key.KeyN, [0x2E] = Key.KeyM, [0x2F] = Key.Period,
        [0x30] = Key.Tab, [0x31] = Key.Space, [0x32] = Key.Backquote, [0x33] = Key.Backspace,
        [0x35] = Key.Escape, [0x36] = Key.MetaRight, [0x37] = Key.MetaLeft, [0x38] = Key.ShiftLeft,
        [0x39] = Key.CapsLock, [0x3A] = Key.AltLeft, [0x3B] = Key.ControlLeft, [0x3C] = Key.ShiftRight,
        [0x3D] = Key.AltRight, [0x3E] = Key.ControlRight,
        [0x40] = Key.F17, [0x41] = Key.NumpadDecimal, [0x43] = Key.NumpadMultiply, [0x45] = Key.NumpadAdd,
        [0x47] = Key.NumLock, [0x48] = Key.AudioVolumeUp, [0x49] = Key.AudioVolumeDown,
        [0x4A] = Key.AudioVolumeMute, [0x4B] = Key.NumpadDivide, [0x4C] = Key.NumpadEnter,
        [0x4E] = Key.NumpadSubtract, [0x4F] = Key.F18, [0x50] = Key.F19,
        [0x52] = Key.Numpad0, [0x53] = Key.Numpad1, [0x54] = Key.Numpad2, [0x55] = Key.Numpad3,
        [0x56] = Key.Numpad4, [0x57] = Key.Numpad5, [0x58] = Key.Numpad6, [0x59] = Key.Numpad7,
        [0x5A] = Key.F20, [0x5B] = Key.Numpad8, [0x5C] = Key.Numpad9, [0x5D] = Key.IntlYen,
        [0x5E] = Key.IntlRo, [0x60] = Key.F5, [0x61] = Key.F6, [0x62] = Key.F7, [0x63] = Key.F3,
        [0x64] = Key.F8, [0x65] = Key.F9, [0x66] = Key.Lang2, [0x67] = Key.F11, [0x68] = Key.Lang1,
        [0x69] = Key.F13, [0x6A] = Key.F16, [0x6B] = Key.F14, [0x6D] = Key.F10, [0x6E] = Key.ContextMenu,
        [0x6F] = Key.F12, [0x71] = Key.F15, [0x72] = Key.Insert, [0x73] = Key.Home, [0x74] = Key.PageUp,
        [0x75] = Key.Delete, [0x76] = Key.F4, [0x77] = Key.End, [0x78] = Key.F2, [0x79] = Key.PageDown,
        [0x7A] = Key.F1, [0x7B] = Key.ArrowLeft, [0x7C] = Key.ArrowRight, [0x7D] = Key.ArrowDown,
        [0x7E] = Key.ArrowUp,
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<Key, int> MacKeyCodesReverse =
        MacKeyCodes.GroupBy(p => p.Value).ToFrozenDictionary(g => g.Key, g => g.First().Key);

    public static Key FromMacKeyCode(int code) => MacKeyCodes.GetValueOrDefault(code, Key.Unknown);

    public static int ToMacKeyCode(Key key) => MacKeyCodesReverse.TryGetValue(key, out var code) ? code : -1;

    /// <summary>macOS mouse button numbers (CGEventField mouseEventButtonNumber).</summary>
    public static Key FromMacMouseButton(int button) => button switch
    {
        0 => Key.MouseLeft,
        1 => Key.MouseRight,
        2 => Key.MouseMiddle,
        3 => Key.MouseX1,
        4 => Key.MouseX2,
        _ => Key.Unknown,
    };
}