namespace MicMute.Core.Hotkeys;

/// <summary>
/// Platform-neutral hotkey matcher that reproduces AutoHotkey v1 semantics used by MicMute 1.x:
/// sided and neutral modifiers, wildcard (*), passthrough (~), custom combinations (A &amp; B) with
/// prefix keys, key-up hotkeys, neutral modifier-only hotkeys firing on release when used alone,
/// and the menu-mask key for suppressed hotkeys held with Alt/Win.
/// <para>
/// Controller hotkeys are chords instead: they fire when one controller holds all of their buttons,
/// in any order, and release when any of them is let go. Controllers can't hide buttons from games,
/// so those events always pass.
/// </para>
/// <para>
/// <see cref="Process"/> is called synchronously from the input hook thread and must stay fast;
/// callbacks are posted to the dispatcher.
/// </para>
/// </summary>
public sealed class HotkeyEngine
{
    private readonly Lock _lock = new();
    private readonly Action<Action> _dispatch;
    private readonly Dictionary<HotkeyDefinition, HotkeyGroup> _groups = [];
    private readonly HashSet<Key> _down = [];
    private readonly HashSet<Key> _suppressed = [];
    private readonly Dictionary<Key, HotkeyGroup> _active = [];
    private readonly HashSet<Key> _prefixesUsed = [];
    private readonly Dictionary<int, HashSet<Key>> _padDown = [];

    // Chords being held, with the controllers holding them. Steam Input and similar tools mirror a
    // controller as a second, virtual one: the chord then fires once, and releases with the last.
    private readonly Dictionary<HotkeyGroup, HashSet<int>> _padActive = [];
    private ArmedHotkey? _armed;
    private bool _maskPending;
    private bool _paused;
    private int _order;

    /// <param name="dispatch">Where callbacks run (e.g. the core event loop). Defaults to inline.</param>
    public HotkeyEngine(Action<Action>? dispatch = null) => _dispatch = dispatch ?? (a => a());

    /// <summary>Raised on the hook thread for every non-injected event (used by the hotkey recorder).</summary>
    public event Action<InputEvent>? RawInput;

    /// <summary>Raised after hotkeys are registered or unregistered (desktop-bound backends rebind).</summary>
    public event Action? RegistrationsChanged;

    /// <summary>Distinct registered hotkeys.</summary>
    public IReadOnlyList<HotkeyDefinition> Definitions
    {
        get
        {
            lock (_lock)
            {
                return _groups.Values.OrderBy(g => g.Order).Select(g => g.Definition).ToList();
            }
        }
    }

    /// <summary>
    /// Fires a registered hotkey directly (used by backends where the desktop matches keys itself,
    /// e.g. the XDG GlobalShortcuts portal). Honors <see cref="Paused"/>.
    /// </summary>
    public void Trigger(HotkeyDefinition definition, HotkeyEventKind kind, long timestampMs = 0)
    {
        List<Action>? callbacks = null;
        lock (_lock)
        {
            if (_paused || !_groups.TryGetValue(definition, out var group))
            {
                return;
            }

            Fire(group, kind, timestampMs, ref callbacks);
        }
        Run(callbacks);
    }

    /// <summary>When set, every event goes to <see cref="RawInput"/> only and is suppressed (hotkey recording).</summary>
    public bool Recording { get; set; }

    public bool Paused
    {
        get
        {
            lock (_lock)
            {
                return _paused;
            }
        }
        set
        {
            List<Action>? callbacks = null;
            lock (_lock)
            {
                if (_paused == value)
                {
                    return;
                }

                _paused = value;
                if (value)
                {
                    callbacks = ReleaseActiveLocked(0);
                }
            }
            Run(callbacks);
        }
    }

    public int RegistrationCount
    {
        get
        {
            lock (_lock)
            {
                return _groups.Values.Sum(g => g.Bindings.Count);
            }
        }
    }

    /// <summary>All keys currently held (physical, side-specific).</summary>
    public IReadOnlyCollection<Key> PressedKeys
    {
        get
        {
            lock (_lock)
            {
                return [.. _down];
            }
        }
    }

    /// <summary>Registers a callback. Identical definitions share one group (v1: one hotkey, many mics).</summary>
    public IDisposable Register(HotkeyDefinition definition, HotkeyCallback callback)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.IsEmpty)
        {
            throw new ArgumentException("Hotkey has no keys.", nameof(definition));
        }

        var binding = new HotkeyRegistration(this, callback);
        lock (_lock)
        {
            if (!_groups.TryGetValue(definition, out var group))
            {
                group = new HotkeyGroup(definition.Clone(), _order++);
                _groups[group.Definition] = group;
            }
            group.Bindings.Add(binding);
            binding.Group = group;
        }
        RegistrationsChanged?.Invoke();
        return binding;
    }

    /// <summary>How many callbacks share this exact hotkey (v1: feedback only for the first).</summary>
    public int CountRegistrations(HotkeyDefinition definition)
    {
        lock (_lock)
        {
            return _groups.TryGetValue(definition, out var group) ? group.Bindings.Count : 0;
        }
    }

    internal void Unregister(HotkeyRegistration binding)
    {
        lock (_lock)
        {
            var group = binding.Group;
            if (group is null || !group.Bindings.Remove(binding))
            {
                return;
            }

            if (group.Bindings.Count == 0)
            {
                _groups.Remove(group.Definition);
                foreach (var key in _active.Where(p => p.Value == group).Select(p => p.Key).ToList())
                {
                    _active.Remove(key);
                }

                _padActive.Remove(group);

                if (_armed?.Group == group)
                {
                    _armed = null;
                }
            }
        }
        RegistrationsChanged?.Invoke();
    }

    /// <summary>Releases every active hotkey (e.g. the backend lost its hook, or hotkeys were paused).</summary>
    public void ReleaseAll(long timestampMs = 0)
    {
        List<Action> callbacks;
        lock (_lock)
        {
            callbacks = ReleaseActiveLocked(timestampMs);
            _down.Clear();
            _suppressed.Clear();
            _prefixesUsed.Clear();
            _padDown.Clear();
            _armed = null;
            _maskPending = false;
        }
        Run(callbacks);
    }

    /// <summary>A controller was disconnected: lets go of everything it held.</summary>
    public void ReleaseDevice(int device, long timestampMs = 0)
    {
        List<Action>? callbacks = null;
        lock (_lock)
        {
            _padDown.Remove(device);
            foreach (var (group, devices) in _padActive.ToList())
            {
                if (devices.Remove(device) && devices.Count == 0)
                {
                    _padActive.Remove(group);
                    Fire(group, HotkeyEventKind.Released, timestampMs, ref callbacks);
                }
            }
        }
        Run(callbacks);
    }

    /// <summary>The buttons a controller holds now.</summary>
    public IReadOnlyCollection<Key> HeldButtons(int device)
    {
        lock (_lock)
        {
            return _padDown.TryGetValue(device, out var held) ? [.. held] : [];
        }
    }

    public InputResult Process(in InputEvent e)
    {
        if (e.IsInjected || e.Key == Key.Unknown)
        {
            return InputResult.Pass;
        }

        RawInput?.Invoke(e);
        if (KeyInfo.IsGamepad(e.Key))
        {
            ProcessGamepad(e);
            return InputResult.Pass;
        }

        if (Recording)
        {
            return new InputResult(Suppress: !KeyInfo.IsMouseButton(e.Key) || e.Key is Key.MouseX1 or Key.MouseX2);
        }

        List<Action>? callbacks = null;
        InputResult result;
        lock (_lock)
        {
            result = KeyInfo.IsWheel(e.Key) ? ProcessWheel(e, ref callbacks)
                : e.IsDown ? ProcessDown(e, ref callbacks)
                : ProcessUp(e, ref callbacks);
        }
        Run(callbacks);
        return result;
    }

    private void ProcessGamepad(in InputEvent e)
    {
        List<Action>? callbacks = null;
        lock (_lock)
        {
            if (!_padDown.TryGetValue(e.Device, out var held))
            {
                _padDown[e.Device] = held = [];
            }

            if (e.IsDown)
            {
                // Held buttons are tracked while recording too, so a chord held across the end of a
                // recording still counts afterwards.
                if (held.Add(e.Key) && !_paused && !Recording && FindChord(e.Key, held) is { } group)
                {
                    if (!_padActive.TryGetValue(group, out var devices))
                    {
                        _padActive[group] = devices = [];
                    }

                    if (devices.Add(e.Device) && devices.Count == 1)
                    {
                        Fire(group, HotkeyEventKind.Pressed, e.TimestampMs, ref callbacks);
                    }
                }
            }
            else if (held.Remove(e.Key))
            {
                foreach (var (group, devices) in _padActive.ToList())
                {
                    if (group.Definition.Keys.Contains(e.Key) && devices.Remove(e.Device) && devices.Count == 0)
                    {
                        _padActive.Remove(group);
                        Fire(group, HotkeyEventKind.Released, e.TimestampMs, ref callbacks);
                    }
                }
            }
        }
        Run(callbacks);
    }

    /// <summary>
    /// The chord that <paramref name="pressed"/> just completed: the one with the most buttons, so
    /// R1 + Cross wins over Cross alone. Other held buttons don't matter (a trigger held to aim).
    /// </summary>
    private HotkeyGroup? FindChord(Key pressed, HashSet<Key> held)
    {
        HotkeyGroup? best = null;
        foreach (var group in _groups.Values)
        {
            var def = group.Definition;
            if (!def.IsGamepad || !def.Keys.Contains(pressed) || !def.Keys.TrueForAll(held.Contains))
            {
                continue;
            }

            if (best is null || def.Keys.Count > best.Definition.Keys.Count
                || (def.Keys.Count == best.Definition.Keys.Count && group.Order < best.Order))
            {
                best = group;
            }
        }
        return best;
    }

    private InputResult ProcessWheel(in InputEvent e, ref List<Action>? callbacks)
    {
        if (_paused)
        {
            return InputResult.Pass;
        }

        var group = FindBest(e.Key, forPrefix: false);
        if (group is null)
        {
            return InputResult.Pass;
        }

        Fire(group, HotkeyEventKind.Pressed, e.TimestampMs, ref callbacks);
        Fire(group, HotkeyEventKind.Released, e.TimestampMs, ref callbacks);
        return Suppressing(group);
    }

    private InputResult ProcessDown(in InputEvent e, ref List<Action>? callbacks)
    {
        var key = e.Key;

        if (e.IsRepeat || _down.Contains(key))
        {
            return new InputResult(_suppressed.Contains(key));
        }

        _down.Add(key);

        // Any other key interrupts an armed "fire on release if pressed alone" hotkey.
        if (_armed is { } armed && armed.Key != key)
        {
            armed.Interrupted = true;
        }

        if (_paused)
        {
            return InputResult.Pass;
        }

        var group = FindBest(key, forPrefix: false);
        var isPrefix = IsUsedAsPrefix(key);

        if (group is not null)
        {
            if (group.Definition.PrefixKey is { } prefix)
            {
                _prefixesUsed.Add(PhysicalHeld(prefix) ?? prefix);
            }

            var releaseOnly = group.Definition.EffectiveTrigger == HotkeyTrigger.Release
                || (isPrefix && !group.Definition.Combo); // a prefix key's own hotkey fires on release
            if (releaseOnly)
            {
                _armed = new ArmedHotkey(group, key, requireAlone: group.Definition.IsModifierOnly || isPrefix);
                // Neutral modifier-only hotkeys keep the modifier working (Shift+A still types "A").
                if (group.Definition.IsModifierOnly && group.Definition.EffectiveTrigger == HotkeyTrigger.Release)
                {
                    return InputResult.Pass;
                }
            }
            else
            {
                _active[key] = group;
                Fire(group, HotkeyEventKind.Pressed, e.TimestampMs, ref callbacks);
                if (!group.Definition.Passthrough && (IsHeldFamily(ModifierFamily.Alt) || IsHeldFamily(ModifierFamily.Meta)))
                {
                    _maskPending = true;
                }
            }

            if (!group.Definition.Passthrough)
            {
                _suppressed.Add(key);
                return new InputResult(Suppress: true);
            }
            return InputResult.Pass;
        }

        if (isPrefix && !PrefixIsPassthrough(key))
        {
            // AHK: a prefix key loses its native function when pressed by itself (unless "~").
            _suppressed.Add(key);
            return new InputResult(Suppress: true);
        }

        if (!KeyInfo.IsModifier(key))
        {
            _maskPending = false; // a real key went through; Alt/Win release won't open menus
        }

        return InputResult.Pass;
    }

    private InputResult ProcessUp(in InputEvent e, ref List<Action>? callbacks)
    {
        var key = e.Key;
        _down.Remove(key);
        _prefixesUsed.Remove(key);

        var suppress = _suppressed.Remove(key);
        var mask = false;

        if (_armed is { } armed && armed.Key == key)
        {
            _armed = null;
            if (!_paused && !(armed.RequireAlone && armed.Interrupted))
            {
                Fire(armed.Group, HotkeyEventKind.Pressed, e.TimestampMs, ref callbacks);
                Fire(armed.Group, HotkeyEventKind.Released, e.TimestampMs, ref callbacks);
                if (!armed.Group.Definition.Passthrough && KeyInfo.FamilyOf(key) is ModifierFamily.Alt or ModifierFamily.Meta)
                {
                    mask = !suppress; // the down went through; mask the release
                }
            }
        }

        if (_active.Remove(key, out var group))
        {
            Fire(group, HotkeyEventKind.Released, e.TimestampMs, ref callbacks);
        }

        if (!suppress && _maskPending && KeyInfo.FamilyOf(key) is ModifierFamily.Alt or ModifierFamily.Meta)
        {
            mask = true;
            if (!IsHeldFamily(ModifierFamily.Alt) && !IsHeldFamily(ModifierFamily.Meta))
            {
                _maskPending = false;
            }
        }

        return new InputResult(suppress, mask);
    }

    private HotkeyGroup? FindBest(Key key, bool forPrefix)
    {
        HotkeyGroup? best = null;
        var bestScore = int.MinValue;
        foreach (var group in _groups.Values)
        {
            var def = group.Definition;
            if (!KeyInfo.Satisfies(key, def.TriggerKey))
            {
                continue;
            }

            if (def.PrefixKey is { } prefix && PhysicalHeld(prefix) is null)
            {
                continue;
            }

            if (!ModifiersMatch(def, key))
            {
                continue;
            }

            // Combos need their prefix held, so they're the most specific; then exact (non-wildcard)
            // matches; then more required modifiers.
            var score = (def.Combo ? 2000 : 0) + (def.Wildcard ? 0 : 1000) + (def.Modifiers.Count() * 10);
            if (score > bestScore || (score == bestScore && group.Order < best!.Order))
            {
                best = group;
                bestScore = score;
            }
        }
        return best;
    }

    private bool ModifiersMatch(HotkeyDefinition def, Key trigger)
    {
        var required = def.Modifiers.ToList();
        var prefix = def.PrefixKey is { } p ? PhysicalHeld(p) : null;

        foreach (var r in required)
        {
            var satisfied = false;
            foreach (var held in _down)
            {
                if (held != trigger && held != prefix && KeyInfo.Satisfies(held, r))
                {
                    satisfied = true;
                    break;
                }
            }
            if (!satisfied)
            {
                return false;
            }
        }

        // Custom combinations behave as if they had the wildcard (AHK).
        if (def.Wildcard || def.Combo)
        {
            return true;
        }

        foreach (var held in _down)
        {
            if (held == trigger || held == prefix || !KeyInfo.IsModifier(held))
            {
                continue;
            }

            if (!required.Any(r => KeyInfo.Satisfies(held, r)))
            {
                return false;
            }
        }
        return true;
    }

    private Key? PhysicalHeld(Key definitionKey)
    {
        foreach (var held in _down)
        {
            if (KeyInfo.Satisfies(held, definitionKey))
            {
                return held;
            }
        }
        return null;
    }

    private bool IsUsedAsPrefix(Key key) =>
        _groups.Values.Any(g => g.Definition.PrefixKey is { } prefix && KeyInfo.Satisfies(key, prefix));

    private bool PrefixIsPassthrough(Key key) =>
        _groups.Values.Where(g => g.Definition.PrefixKey is { } prefix && KeyInfo.Satisfies(key, prefix))
            .All(g => g.Definition.Passthrough);

    private bool IsHeldFamily(ModifierFamily family) => _down.Any(k => KeyInfo.FamilyOf(k) == family);

    private static InputResult Suppressing(HotkeyGroup group) => new(!group.Definition.Passthrough);

    private void Fire(HotkeyGroup group, HotkeyEventKind kind, long timestamp, ref List<Action>? callbacks)
    {
        callbacks ??= [];
        foreach (var binding in group.Bindings)
        {
            var callback = binding.Callback;
            callbacks.Add(() => callback(kind, timestamp));
        }
    }

    private List<Action> ReleaseActiveLocked(long timestamp)
    {
        List<Action>? callbacks = null;
        foreach (var group in _active.Values.Distinct().Concat(_padActive.Keys))
        {
            Fire(group, HotkeyEventKind.Released, timestamp, ref callbacks);
        }

        _active.Clear();
        _padActive.Clear();
        _armed = null;
        return callbacks ?? [];
    }

    private void Run(List<Action>? callbacks)
    {
        if (callbacks is null || callbacks.Count == 0)
        {
            return;
        }

        foreach (var callback in callbacks)
        {
            _dispatch(callback);
        }
    }
}