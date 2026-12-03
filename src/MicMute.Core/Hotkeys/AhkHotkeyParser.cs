using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace MicMute.Core.Hotkeys;

/// <summary>
/// Converts AutoHotkey v1 hotkey strings (as stored by MicMute 1.x) into <see cref="HotkeyDefinition"/>.
/// Supports the "*", "~", "$" prefixes, "&lt;"/"&gt;" sided modifier symbols, "^ ! + #",
/// custom combinations ("A &amp; B"), the " UP" suffix, VKxx / SCxxx codes and AHK key names.
/// </summary>
public static class AhkHotkeyParser
{
    /// <summary>
    /// Optional layout-aware VK translation. On Windows the migration passes a mapper based on
    /// <c>MapVirtualKeyEx</c> with the user's current layout, so letter VKs recorded on e.g. AZERTY
    /// map back to the physical key the user pressed. Return <see cref="Key.Unknown"/> to fall back
    /// to the US-layout table.
    /// </summary>
    public delegate Key VirtualKeyMapper(int virtualKey);

    public static HotkeyDefinition Parse(string hotkey, VirtualKeyMapper? vkMapper = null) =>
        TryParse(hotkey, out var result, out var error, vkMapper)
            ? result
            : throw new FormatException($"Invalid hotkey '{hotkey}': {error}");

    public static bool TryParse(
        string? hotkey,
        [NotNullWhen(true)] out HotkeyDefinition? result,
        [NotNullWhen(false)] out string? error,
        VirtualKeyMapper? vkMapper = null)
    {
        result = null;
        error = null;

        var text = hotkey?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            error = "empty hotkey";
            return false;
        }

        var definition = new HotkeyDefinition { Legacy = hotkey };

        // " UP" suffix (key-up hotkey).
        if (text.Length > 3 && text.EndsWith(" up", StringComparison.OrdinalIgnoreCase) && char.IsWhiteSpace(text[^3]))
        {
            definition.Trigger = HotkeyTrigger.Release;
            text = text[..^3].TrimEnd();
        }

        // Prefix symbols. A single remaining character is always the key itself (e.g. "+" or "^").
        var modifiers = new List<Key>();
        char? side = null;
        var i = 0;
        while (i < text.Length - 1)
        {
            var c = text[i];
            if (c == '&' || char.IsWhiteSpace(c))
            {
                break;
            }

            switch (c)
            {
                case '*':
                    definition.Wildcard = true;
                    break;
                case '~':
                    definition.Passthrough = true;
                    break;
                case '$':
                    break; // "use hook": always true for MicMute 2
                case '<':
                case '>':
                    side = c;
                    break;
                case '^':
                case '!':
                case '+':
                case '#':
                    modifiers.Add(SymbolToModifier(c, side));
                    side = null;
                    break;
                default:
                    goto endOfPrefix;
            }
            i++;
        }
    endOfPrefix:
        var rest = text[i..].Trim();
        if (rest.Length == 0)
        {
            error = "no key after modifiers";
            return false;
        }

        // Custom combination "Prefix & Key" (spaces around '&' are optional; "&" alone is a valid key name).
        var ampIndex = rest.Length > 1 ? rest.IndexOf('&', 1) : -1;
        if (ampIndex > 0)
        {
            var left = rest[..ampIndex].Trim();
            var right = rest[(ampIndex + 1)..].Trim();
            if (left.Length == 0 || right.Length == 0)
            {
                error = "incomplete custom combination";
                return false;
            }

            // AHK allows "~" (and "*") in front of the second key of a combination; treat as global flags.
            right = StripInnerPrefixes(right, definition);

            if (!TryParseKeyName(left, vkMapper, out var prefixKey))
            {
                error = $"unknown key '{left}'";
                return false;
            }
            if (!TryParseKeyName(right, vkMapper, out var triggerKey))
            {
                error = $"unknown key '{right}'";
                return false;
            }

            definition.Combo = true;
            definition.Keys = [.. SortModifiers(modifiers), prefixKey, triggerKey];
        }
        else
        {
            if (!TryParseKeyName(rest, vkMapper, out var key))
            {
                error = $"unknown key '{rest}'";
                return false;
            }
            definition.Keys = [.. SortModifiers(modifiers), key];
        }

        if (definition.Keys.Distinct().Count() != definition.Keys.Count)
        {
            error = "duplicate keys";
            return false;
        }

        result = definition;
        return true;
    }

    private static string StripInnerPrefixes(string text, HotkeyDefinition definition)
    {
        var i = 0;
        while (i < text.Length - 1 && text[i] is '~' or '*' or '$')
        {
            if (text[i] == '~')
            {
                definition.Passthrough = true;
            }
            else if (text[i] == '*')
            {
                definition.Wildcard = true;
            }

            i++;
        }
        return text[i..];
    }

    private static IEnumerable<Key> SortModifiers(List<Key> modifiers) =>
        modifiers.Distinct().OrderBy(KeyInfo.RecorderOrder);

    private static Key SymbolToModifier(char symbol, char? side) => (symbol, side) switch
    {
        ('^', '<') => Key.ControlLeft,
        ('^', '>') => Key.ControlRight,
        ('^', _) => Key.Control,
        ('!', '<') => Key.AltLeft,
        ('!', '>') => Key.AltRight,
        ('!', _) => Key.Alt,
        ('+', '<') => Key.ShiftLeft,
        ('+', '>') => Key.ShiftRight,
        ('+', _) => Key.Shift,
        ('#', '>') => Key.MetaRight,
        ('#', '<') => Key.MetaLeft,
        _ => Key.Meta,
    };

    /// <summary>Resolves a single AHK key name, VKxx(SCxxx) or SCxxx code.</summary>
    public static bool TryParseKeyName(string name, VirtualKeyMapper? vkMapper, out Key key)
    {
        key = Key.Unknown;
        name = name.Trim();
        if (name.Length == 0)
        {
            return false;
        }

        // VKnn or VKnnSCnnn
        if (name.Length > 2 && name.StartsWith("vk", StringComparison.OrdinalIgnoreCase))
        {
            var body = name[2..];
            var scIndex = body.IndexOf("sc", StringComparison.OrdinalIgnoreCase);
            var vkText = scIndex >= 0 ? body[..scIndex] : body;
            if (!int.TryParse(vkText, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var vk))
            {
                return false;
            }

            // Prefer the scan code when present: it identifies the physical key.
            if (scIndex >= 0
                && int.TryParse(body[(scIndex + 2)..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var scFromVk))
            {
                key = KeyMaps.FromScanCode(scFromVk);
                if (key != Key.Unknown)
                {
                    return true;
                }
            }

            // Modifiers, mouse buttons and other layout-independent VKs never go through the layout mapper.
            var fixedKey = KeyMaps.FromWindowsVirtualKey(vk);
            if (fixedKey != Key.Unknown && !IsLayoutDependentVk(vk))
            {
                key = fixedKey;
                return true;
            }

            var mapped = vkMapper?.Invoke(vk) ?? Key.Unknown;
            key = mapped != Key.Unknown ? mapped : fixedKey;
            return key != Key.Unknown;
        }

        // SCnnn
        if (name.Length > 2 && name.StartsWith("sc", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sc))
        {
            key = KeyMaps.FromScanCode(sc);
            return key != Key.Unknown;
        }

        if (KeyNames.TryGetValue(name, out key))
        {
            return true;
        }

        if (name.Length == 1)
        {
            var c = char.ToLowerInvariant(name[0]);
            if (c is >= 'a' and <= 'z')
            {
                key = Key.KeyA + (c - 'a');
                return true;
            }
            if (c is >= '0' and <= '9')
            {
                key = Key.Digit0 + (c - '0');
                return true;
            }
            if (KeySymbols.TryGetValue(c, out key))
            {
                return true;
            }
        }

        key = Key.Unknown;
        return false;
    }

    /// <summary>VKs whose physical key depends on the keyboard layout (letters, digits, OEM keys).</summary>
    private static bool IsLayoutDependentVk(int vk) =>
        vk is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A) or (>= 0xBA and <= 0xC0) or (>= 0xDB and <= 0xDF) or 0xE2;

    private static readonly FrozenDictionary<char, Key> KeySymbols = new Dictionary<char, Key>
    {
        ['`'] = Key.Backquote, ['-'] = Key.Minus, ['='] = Key.Equal, ['['] = Key.BracketLeft,
        [']'] = Key.BracketRight, ['\\'] = Key.Backslash, [';'] = Key.Semicolon, ['\''] = Key.Quote,
        [','] = Key.Comma, ['.'] = Key.Period, ['/'] = Key.Slash,
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, Key> KeyNames = BuildNames();

    private static FrozenDictionary<string, Key> BuildNames()
    {
        var map = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase)
        {
            ["LButton"] = Key.MouseLeft, ["RButton"] = Key.MouseRight, ["MButton"] = Key.MouseMiddle,
            ["XButton1"] = Key.MouseX1, ["XButton2"] = Key.MouseX2,
            ["WheelUp"] = Key.WheelUp, ["WheelDown"] = Key.WheelDown,
            ["WheelLeft"] = Key.WheelLeft, ["WheelRight"] = Key.WheelRight,
            ["Shift"] = Key.Shift, ["LShift"] = Key.ShiftLeft, ["RShift"] = Key.ShiftRight,
            ["Control"] = Key.Control, ["Ctrl"] = Key.Control,
            ["LControl"] = Key.ControlLeft, ["LCtrl"] = Key.ControlLeft,
            ["RControl"] = Key.ControlRight, ["RCtrl"] = Key.ControlRight,
            ["Alt"] = Key.Alt, ["LAlt"] = Key.AltLeft, ["RAlt"] = Key.AltRight,
            ["Win"] = Key.MetaLeft, ["LWin"] = Key.MetaLeft, ["RWin"] = Key.MetaRight,
            ["AppsKey"] = Key.ContextMenu,
            ["Space"] = Key.Space, ["Tab"] = Key.Tab, ["Enter"] = Key.Enter, ["Return"] = Key.Enter,
            ["Escape"] = Key.Escape, ["Esc"] = Key.Escape, ["Backspace"] = Key.Backspace, ["BS"] = Key.Backspace,
            ["Delete"] = Key.Delete, ["Del"] = Key.Delete, ["Insert"] = Key.Insert, ["Ins"] = Key.Insert,
            ["Home"] = Key.Home, ["End"] = Key.End, ["PgUp"] = Key.PageUp, ["PgDn"] = Key.PageDown,
            ["Up"] = Key.ArrowUp, ["Down"] = Key.ArrowDown, ["Left"] = Key.ArrowLeft, ["Right"] = Key.ArrowRight,
            ["ScrollLock"] = Key.ScrollLock, ["CapsLock"] = Key.CapsLock, ["NumLock"] = Key.NumLock,
            ["PrintScreen"] = Key.PrintScreen, ["Pause"] = Key.Pause, ["Break"] = Key.Pause,
            ["NumpadDot"] = Key.NumpadDecimal, ["NumpadDel"] = Key.NumpadDecimal,
            ["NumpadDiv"] = Key.NumpadDivide, ["NumpadMult"] = Key.NumpadMultiply,
            ["NumpadAdd"] = Key.NumpadAdd, ["NumpadSub"] = Key.NumpadSubtract, ["NumpadEnter"] = Key.NumpadEnter,
            ["NumpadIns"] = Key.Numpad0, ["NumpadEnd"] = Key.Numpad1, ["NumpadDown"] = Key.Numpad2,
            ["NumpadPgDn"] = Key.Numpad3, ["NumpadLeft"] = Key.Numpad4, ["NumpadClear"] = Key.Numpad5,
            ["NumpadRight"] = Key.Numpad6, ["NumpadHome"] = Key.Numpad7, ["NumpadUp"] = Key.Numpad8,
            ["NumpadPgUp"] = Key.Numpad9,
            ["Browser_Back"] = Key.BrowserBack, ["Browser_Forward"] = Key.BrowserForward,
            ["Browser_Refresh"] = Key.BrowserRefresh, ["Browser_Stop"] = Key.BrowserStop,
            ["Browser_Search"] = Key.BrowserSearch, ["Browser_Favorites"] = Key.BrowserFavorites,
            ["Browser_Home"] = Key.BrowserHome,
            ["Volume_Mute"] = Key.AudioVolumeMute, ["Volume_Down"] = Key.AudioVolumeDown,
            ["Volume_Up"] = Key.AudioVolumeUp,
            ["Media_Next"] = Key.MediaTrackNext, ["Media_Prev"] = Key.MediaTrackPrevious,
            ["Media_Stop"] = Key.MediaStop, ["Media_Play_Pause"] = Key.MediaPlayPause,
            ["Launch_Mail"] = Key.LaunchMail, ["Launch_Media"] = Key.LaunchMediaPlayer,
            ["Launch_App1"] = Key.LaunchApp1, ["Launch_App2"] = Key.LaunchApp2,
        };
        for (var n = 0; n <= 9; n++)
        {
            map["Numpad" + n] = Key.Numpad0 + n;
        }

        for (var n = 1; n <= 24; n++)
        {
            map["F" + n] = Key.F1 + n - 1;
        }

        return map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}