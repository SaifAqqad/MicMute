using System.Text.Json.Serialization;

namespace MicMute.Core.Hotkeys;

/// <summary>
/// A platform-neutral hotkey. <see cref="Keys"/> lists the required modifiers first and the
/// trigger key last. For custom combinations (<see cref="Combo"/>, AHK "A &amp; B") the list is
/// <c>[modifiers..., prefix, trigger]</c>. A controller hotkey (<see cref="IsGamepad"/>) is a chord of
/// up to four buttons held on one controller, in any order.
/// </summary>
public sealed class HotkeyDefinition : IEquatable<HotkeyDefinition>
{
    public List<Key> Keys { get; set; } = [];

    /// <summary>The key also reaches other apps (AHK "~").</summary>
    public bool Passthrough { get; set; }

    /// <summary>Fire even when extra modifiers are held (AHK "*").</summary>
    public bool Wildcard { get; set; }

    /// <summary>Custom two-key combination: the second-to-last key is a prefix that must be held.</summary>
    public bool Combo { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter<HotkeyTrigger>))]
    public HotkeyTrigger Trigger { get; set; } = HotkeyTrigger.Press;

    /// <summary>The original v1 (AutoHotkey) hotkey string, kept for diagnostics only.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Legacy { get; set; }

    /// <summary>
    /// The kind of controller a controller hotkey was recorded with, so it's shown with that
    /// controller's names ("R1 + Cross" rather than "RB + A"). It doesn't change what it matches.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GamepadLayout? Gamepad { get; set; }

    /// <summary>All of the keys are controller buttons.</summary>
    [JsonIgnore]
    public bool IsGamepad => Keys.Count > 0 && Keys.TrueForAll(KeyInfo.IsGamepad);

    [JsonIgnore]
    public bool IsEmpty => Keys.Count == 0;

    [JsonIgnore]
    public Key TriggerKey => Keys.Count == 0 ? Key.Unknown : Keys[^1];

    [JsonIgnore]
    public Key? PrefixKey => Combo && Keys.Count >= 2 ? Keys[^2] : null;

    /// <summary>Modifiers that must be held (excludes the prefix of a combo and the trigger).</summary>
    [JsonIgnore]
    public IEnumerable<Key> Modifiers => Keys.Take(Math.Max(0, Keys.Count - (Combo ? 2 : 1)));

    /// <summary>True when the hotkey is a single modifier key such as Right Shift.</summary>
    [JsonIgnore]
    public bool IsModifierOnly => Keys.Count == 1 && KeyInfo.IsModifier(Keys[0]);

    /// <summary>
    /// The trigger behavior the engine actually uses. AutoHotkey fires neutral modifier-only
    /// hotkeys (e.g. "Shift::") on release unless they have the "~" prefix.
    /// </summary>
    [JsonIgnore]
    public HotkeyTrigger EffectiveTrigger =>
        Trigger == HotkeyTrigger.Release || (IsModifierOnly && KeyInfo.IsNeutralModifier(Keys[0]) && !Passthrough)
            ? HotkeyTrigger.Release
            : HotkeyTrigger.Press;

    public HotkeyDefinition Clone() => new()
    {
        Keys = [.. Keys],
        Passthrough = Passthrough,
        Wildcard = Wildcard,
        Combo = Combo,
        Trigger = Trigger,
        Legacy = Legacy,
        Gamepad = Gamepad,
    };

    public string ToDisplayString(KeyDisplayStyle style = KeyDisplayStyle.Default) =>
        string.Join(" + ", Keys.Select(k => KeyInfo.IsGamepad(k) ? GamepadLabels.Label(k, Gamepad ?? GamepadLayout.Generic) : KeyInfo.DisplayName(k, style)));

    public override string ToString() => ToDisplayString();

    public bool Equals(HotkeyDefinition? other) =>
        other is not null
        && Keys.SequenceEqual(other.Keys)
        && Passthrough == other.Passthrough
        && Wildcard == other.Wildcard
        && Combo == other.Combo
        && Trigger == other.Trigger;

    public override bool Equals(object? obj) => Equals(obj as HotkeyDefinition);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var key in Keys)
        {
            hash.Add(key);
        }

        hash.Add(Passthrough);
        hash.Add(Wildcard);
        hash.Add(Combo);
        hash.Add(Trigger);
        return hash.ToHashCode();
    }
}