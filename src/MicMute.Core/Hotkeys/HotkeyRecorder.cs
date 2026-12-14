using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;

namespace MicMute.Core.Hotkeys;

/// <summary>
/// Builds a hotkey from the keys pressed while recording, with MicMute 1.x's rules: up to 5 keys;
/// modifiers first (Ctrl, Alt, Shift, Win); 1 key, 2 keys (a custom combination), 1 modifier + 1 key,
/// 2 modifiers (+ at most 1 key), or 3–4 modifiers + exactly 1 key. Modifier-only hotkeys are allowed
/// (e.g. Right Shift alone, or Ctrl + Alt). A lone modifier keeps its side, since Right Shift is
/// picked so that Left Shift still works normally; in a combination, modifiers match either side,
/// like other apps' shortcuts. Controller buttons make a chord of up to four buttons instead, which
/// can't be mixed with keys.
/// </summary>
public static class HotkeyRecorder
{
    /// <summary>
    /// Left and right clicks can't be recorded: they're how the user presses Record/Stop, and as a
    /// hotkey they would block normal clicking.
    /// </summary>
    public static bool IsRecordable(Key key) => key is not (Key.Unknown or Key.MouseLeft or Key.MouseRight);

    public static HotkeyDefinition? TryBuild(IReadOnlyList<Key> pressedInOrder, RecorderOptions options, out string? error)
    {
        error = null;
        var unique = pressedInOrder.Where(IsRecordable).Distinct().Take(5).ToList();
        if (unique.Count == 0)
        {
            error = Localizer.Current.Get(StringsKeys.hotkey_error_noKeys);
            return null;
        }

        if (unique.Any(KeyInfo.IsGamepad))
        {
            return BuildGamepad(unique, options, out error);
        }

        var modifiers = unique.Where(KeyInfo.IsModifier).Select(k => KeepsSides(unique) ? k : KeyInfo.ToNeutral(k)).Distinct().OrderBy(KeyInfo.RecorderOrder).ToList();
        var keys = unique.Where(k => !KeyInfo.IsModifier(k)).ToList();

        switch (modifiers.Count)
        {
            case 0 or 1:
                // (1 or 2 keys) | (1 modifier + 1 key): extra keys are dropped like v1.
                var room = 2 - modifiers.Count;
                if (keys.Count > room)
                {
                    keys = keys.Take(room).ToList();
                }

                break;
            case 2 when keys.Count > 1:
            case 3 or 4 when keys.Count != 1:
            case > 4:
                error = Localizer.Current.Get(modifiers.Count >= 3 ? StringsKeys.hotkey_error_manyModifiers : StringsKeys.hotkey_error_twoModifiers);
                return null;
        }

        var definition = new HotkeyDefinition { Passthrough = options.Passthrough };

        if (keys.Count == 0)
        {
            // Modifier-only: a single modifier, or e.g. Ctrl + Alt (the last modifier is the trigger).
            definition.Keys = [.. modifiers];
            if (modifiers.Count == 1 && KeyInfo.IsNeutralModifier(modifiers[0]))
            {
                // Both sides of one modifier pressed together. v1 added "~" so a neutral modifier
                // fires on press and keeps working.
                definition.Passthrough = true;
            }

            definition.Wildcard = options.Wildcard;
        }
        else if (modifiers.Count == 0 && keys.Count == 2)
        {
            definition.Combo = true; // v1 "A & B"; the wildcard option doesn't apply
            definition.Keys = [.. keys];
        }
        else
        {
            definition.Keys = [.. modifiers, .. keys];
            definition.Wildcard = options.Wildcard;
        }

        return definition;
    }

    /// <summary>The most buttons a controller hotkey can have: more can't be held comfortably.</summary>
    public const int MaxGamepadButtons = 4;

    private static HotkeyDefinition? BuildGamepad(List<Key> unique, RecorderOptions options, out string? error)
    {
        error = null;
        if (!unique.TrueForAll(KeyInfo.IsGamepad))
        {
            error = Localizer.Current.Get(StringsKeys.hotkey_error_gamepadMixed);
            return null;
        }

        // Controllers can't hide a button from games, so these always pass through.
        return new HotkeyDefinition
        {
            Keys = [.. unique.Take(MaxGamepadButtons).OrderBy(KeyInfo.GamepadOrder)],
            Passthrough = true,
            Gamepad = options.Gamepad,
        };
    }

    /// <summary>Whether the recorded keys keep their left/right side: only a lone key does.</summary>
    public static bool KeepsSides(IReadOnlyCollection<Key> pressed) => pressed.Count == 1;

    /// <summary>Re-applies option toggles to an existing hotkey (passthrough/wildcard).</summary>
    public static HotkeyDefinition WithOptions(HotkeyDefinition hotkey, bool passthrough, bool wildcard)
    {
        var clone = hotkey.Clone();
        if (clone.IsGamepad)
        {
            return clone;
        }

        clone.Passthrough = passthrough;
        clone.Wildcard = !clone.Combo && wildcard;
        clone.Legacy = null;
        return clone;
    }
}