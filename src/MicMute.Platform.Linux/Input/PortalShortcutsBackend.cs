using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Input;
using MicMute.Platform.Linux.DBus;
using RentADeveloper.ResXLocalization;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Input;

/// <summary>
/// "Desktop shortcuts": the XDG GlobalShortcuts portal (KDE Plasma, GNOME 48+, Hyprland, …).
/// The desktop owns and confirms the key bindings; MicMute suggests the recorded keys as the
/// preferred trigger and receives Activated/Deactivated signals. Works inside Flatpak.
/// </summary>
public sealed class PortalShortcutsBackend : IInputBackend
{
    private delegate void RequestBody(ref MessageWriter writer, string handleToken);

    private const string Source = "Portal";
    private const string PortalName = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private const string Interface = "org.freedesktop.portal.GlobalShortcuts";

    private readonly Dictionary<string, HotkeyDefinition> _byId = [];
    private readonly List<IDisposable> _subscriptions = [];
    private readonly SemaphoreSlim _bindLock = new(1, 1);
    private HotkeyEngine? _engine;
    private string? _session;
    private Timer? _rebind;

    public string Name => Localizer.Current.Get(StringsKeys.input_portal);

    public InputCapabilities Capabilities => InputCapabilities.KeyRelease | InputCapabilities.DesktopBound;

    public InputBackendStatus Status { get; private set; } = InputBackendStatus.Stopped;

    /// <summary>Kept as a function so it reads in the current language when the language changes.</summary>
    private Func<string>? _statusMessage;

    public string? StatusMessage => _statusMessage?.Invoke();

    /// <summary>What the desktop actually bound, by MicMute hotkey (from BindShortcuts / ShortcutsChanged).</summary>
    public IReadOnlyDictionary<string, string> BoundTriggers => _bound;

    private readonly Dictionary<string, string> _bound = [];

    public event Action? StatusChanged;

    public static async Task<bool> IsAvailableAsync()
    {
        try
        {
            var version = await Bus.GetPropertyAsync(PortalName, PortalPath, Interface, "version").ConfigureAwait(false);
            return version.GetUInt32() >= 1;
        }
        catch
        {
            return false;
        }
    }

    public void Start(HotkeyEngine engine)
    {
        _engine = engine;
        _rebind = new Timer(_ => _ = BindAsync(), null, Timeout.Infinite, Timeout.Infinite);
        engine.RegistrationsChanged += ScheduleRebind;
        _ = StartAsync();
    }

    private void ScheduleRebind() => _rebind?.Change(500, Timeout.Infinite);

    private async Task StartAsync()
    {
        try
        {
            if (!await IsAvailableAsync().ConfigureAwait(false))
            {
                SetStatus(InputBackendStatus.Failed, () => Localizer.Current.Get(StringsKeys.input_portal_missing));
                return;
            }

            _subscriptions.Add(await Bus.WatchSignalAsync(PortalName, PortalPath, Interface, "Activated", m => OnShortcut(m, HotkeyEventKind.Pressed)).ConfigureAwait(false));
            _subscriptions.Add(await Bus.WatchSignalAsync(PortalName, PortalPath, Interface, "Deactivated", m => OnShortcut(m, HotkeyEventKind.Released)).ConfigureAwait(false));
            _subscriptions.Add(await Bus.WatchSignalAsync(PortalName, PortalPath, Interface, "ShortcutsChanged", OnShortcutsChanged).ConfigureAwait(false));

            var token = "micmute_session_" + Random.Shared.Next(100000, 999999);
            var results = await RequestAsync("CreateSession", "a{sv}", (ref MessageWriter w, string handle) => Bus.WriteOptions(ref w,
                ("handle_token", VariantValue.String(handle)),
                ("session_handle_token", VariantValue.String(token)))).ConfigureAwait(false);
            if (results is null || !results.TryGetValue("session_handle", out var handle))
            {
                SetStatus(InputBackendStatus.Failed, () => Localizer.Current.Get(StringsKeys.input_portal_refused));
                return;
            }
            _session = handle.Type == VariantValueType.ObjectPath ? handle.GetObjectPath().ToString() : handle.GetString();
            SetStatus(InputBackendStatus.Running, () => Localizer.Current.Get(StringsKeys.input_portal_running));
            await BindAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Global Shortcuts portal failed", ex);
            SetStatus(InputBackendStatus.Failed, () => ex.Message);
        }
    }

    private async Task BindAsync()
    {
        if (_engine is null || _session is null)
        {
            return;
        }

        await _bindLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // Controller hotkeys are read by MicMute itself, never bound by the desktop.
            var definitions = _engine.Definitions.Where(d => !d.IsGamepad).ToList();
            lock (_byId)
            {
                _byId.Clear();
                foreach (var d in definitions)
                {
                    _byId[ShortcutId(d)] = d;
                }
            }

            var results = await RequestAsync("BindShortcuts", "oa(sa{sv})sa{sv}", (ref MessageWriter w, string handle) =>
            {
                w.WriteObjectPath(_session);
                var array = w.WriteArrayStart(DBusType.Struct);
                foreach (var definition in definitions)
                {
                    w.WriteStructureStart();
                    w.WriteString(ShortcutId(definition));
                    var entries = new List<(string, VariantValue)> { ("description", VariantValue.String("MicMute: " + definition.ToDisplayString(KeyDisplayStyle.Linux))) };
                    if (ToPreferredTrigger(definition) is { } trigger)
                    {
                        entries.Add(("preferred_trigger", VariantValue.String(trigger)));
                    }

                    Bus.WriteOptions(ref w, [.. entries]);
                }
                w.WriteArrayEnd(array);
                w.WriteString(string.Empty); // parent window
                Bus.WriteOptions(ref w, ("handle_token", VariantValue.String(handle)));
            }).ConfigureAwait(false);

            if (results?.TryGetValue("shortcuts", out var shortcuts) == true)
            {
                ReadBound(shortcuts);
            }

            Log.Info(Source, $"Bound {definitions.Count} shortcut(s) with the desktop");
        }
        catch (Exception ex)
        {
            Log.Error(Source, "BindShortcuts failed", ex);
        }
        finally
        {
            _bindLock.Release();
        }
    }

    /// <summary>
    /// Calls a portal method that answers through an org.freedesktop.portal.Request Response signal.
    /// The body must write <c>handle_token</c> = the token it's given, so we can subscribe first.
    /// </summary>
    private static async Task<Dictionary<string, VariantValue>?> RequestAsync(string method, string signature, RequestBody body)
    {
        var token = "micmute_" + Random.Shared.Next(100000, 999999);
        var tcs = new TaskCompletionSource<Dictionary<string, VariantValue>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var subscription = await Bus.WatchSignalAsync(PortalName, Bus.PortalRequestPath(token), "org.freedesktop.portal.Request", "Response", message =>
        {
            var reader = message.GetBodyReader();
            var response = reader.ReadUInt32();
            var results = reader.ReadDictionaryOfStringToVariantValue();
            tcs.TrySetResult(response == 0 ? results : null);
        }).ConfigureAwait(false);

        try
        {
            await Bus.CallAsync(PortalName, PortalPath, Interface, method, signature, (ref MessageWriter w) => body(ref w, token)).ConfigureAwait(false);
            return await tcs.Task.WaitAsync(TimeSpan.FromMinutes(2)).ConfigureAwait(false);
        }
        finally
        {
            subscription.Dispose();
        }
    }

    private void OnShortcut(Message message, HotkeyEventKind kind)
    {
        var reader = message.GetBodyReader();
        var session = reader.ReadObjectPathAsString();
        var id = reader.ReadString();
        var timestamp = (long)reader.ReadUInt64();
        if (session != _session)
        {
            return;
        }

        HotkeyDefinition? definition;
        lock (_byId)
        {
            _byId.TryGetValue(id, out definition);
        }

        if (definition is not null)
        {
            _engine?.Trigger(definition, kind, timestamp);
        }
    }

    private void OnShortcutsChanged(Message message)
    {
        var reader = message.GetBodyReader();
        if (reader.ReadObjectPathAsString() != _session)
        {
            return;
        }

        ReadBound(reader.ReadVariantValue());
    }

    private void ReadBound(VariantValue shortcuts)
    {
        lock (_bound)
        {
            _bound.Clear();
            for (var i = 0; i < shortcuts.Count; i++)
            {
                var item = shortcuts.GetItem(i);
                var id = item.GetItem(0).GetString();
                var props = item.GetItem(1);
                var trigger = props.GetDictionary<string, VariantValue>().TryGetValue("trigger_description", out var t) ? t.GetString() : string.Empty;
                _bound[id] = trigger;
            }
        }
        StatusChanged?.Invoke();
    }

    public void Stop()
    {
        if (_engine is not null)
        {
            _engine.RegistrationsChanged -= ScheduleRebind;
        }

        _rebind?.Dispose();
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
        if (_session is not null)
        {
            _ = Bus.CallAsync(PortalName, _session, "org.freedesktop.portal.Session", "Close").ContinueWith(_ => { });
        }

        _session = null;
        SetStatus(InputBackendStatus.Stopped, null);
    }

    public void Dispose() => Stop();

    private void SetStatus(InputBackendStatus status, Func<string>? message)
    {
        Status = status;
        _statusMessage = message;
        if (message is not null)
        {
            Log.Info(Source, message());
        }

        StatusChanged?.Invoke();
    }

    /// <summary>Stable shortcut ID for a hotkey (the desktop remembers the user's binding per ID).</summary>
    public static string ShortcutId(HotkeyDefinition definition)
    {
        var sb = new StringBuilder("micmute-");
        sb.Append(string.Join('-', definition.Keys.Select(k => k.ToString().ToLowerInvariant())));
        if (definition.Combo)
        {
            sb.Append("-combo");
        }

        return sb.ToString();
    }

    /// <summary>Converts to the XDG shortcuts format, e.g. "CTRL+SHIFT+m"; null when not expressible.</summary>
    public static string? ToPreferredTrigger(HotkeyDefinition definition)
    {
        if (definition.IsModifierOnly || definition.Combo || definition.Keys.Any(KeyInfo.IsMouseButton) || definition.Keys.Any(KeyInfo.IsWheel))
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var modifier in definition.Modifiers.Select(KeyInfo.FamilyOf).Distinct())
        {
            parts.Add(modifier switch
            {
                ModifierFamily.Control => "CTRL",
                ModifierFamily.Alt => "ALT",
                ModifierFamily.Shift => "SHIFT",
                _ => "LOGO",
            });
        }

        var key = definition.TriggerKey;
        var keysym = key switch
        {
            >= Key.KeyA and <= Key.KeyZ => ((char)('a' + (key - Key.KeyA))).ToString(),
            >= Key.Digit0 and <= Key.Digit9 => ((char)('0' + (key - Key.Digit0))).ToString(),
            >= Key.F1 and <= Key.F24 => "F" + (key - Key.F1 + 1),
            >= Key.Numpad0 and <= Key.Numpad9 => "KP_" + (key - Key.Numpad0),
            Key.Space => "space",
            Key.Enter => "Return",
            Key.Escape => "Escape",
            Key.Tab => "Tab",
            Key.Backspace => "BackSpace",
            Key.Insert => "Insert",
            Key.Delete => "Delete",
            Key.Home => "Home",
            Key.End => "End",
            Key.PageUp => "Prior",
            Key.PageDown => "Next",
            Key.ArrowUp => "Up",
            Key.ArrowDown => "Down",
            Key.ArrowLeft => "Left",
            Key.ArrowRight => "Right",
            Key.Pause => "Pause",
            Key.ScrollLock => "Scroll_Lock",
            Key.PrintScreen => "Print",
            Key.Backquote => "grave",
            Key.Minus => "minus",
            Key.Equal => "equal",
            Key.BracketLeft => "bracketleft",
            Key.BracketRight => "bracketright",
            Key.Backslash => "backslash",
            Key.Semicolon => "semicolon",
            Key.Quote => "apostrophe",
            Key.Comma => "comma",
            Key.Period => "period",
            Key.Slash => "slash",
            Key.AudioVolumeMute => "XF86AudioMute",
            Key.MediaPlayPause => "XF86AudioPlay",
            _ => null,
        };
        if (keysym is null)
        {
            return null;
        }

        parts.Add(keysym);
        return string.Join('+', parts);
    }
}