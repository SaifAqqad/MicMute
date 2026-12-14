using MicMute.Core.Hotkeys;

namespace MicMute.App.ViewModels;

/// <summary>One key of a hotkey as shown: a keycap with its name, or a controller button drawn in its brand's style.</summary>
public sealed record Keycap(string Text, Key Key, GamepadLayout Layout)
{
    public bool IsGamepad => KeyInfo.IsGamepad(Key);

    public static Keycap For(Key key, GamepadLayout layout, KeyDisplayStyle style) =>
        new(KeyInfo.IsGamepad(key) ? GamepadLabels.Label(key, layout) : KeyInfo.DisplayName(key, style), key, layout);
}