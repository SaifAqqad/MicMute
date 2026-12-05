using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>
/// Tray icon via the StatusNotifierItem spec + com.canonical.dbusmenu (KDE Plasma, Cinnamon/Xfce
/// through xapp-sn-watcher, GNOME with the AppIndicator extension, waybar, …). Icons use the
/// freedesktop icon theme so they match Breeze/Adwaita/Mint-Y.
/// </summary>
public sealed class StatusNotifierTray : ITrayService
{
    internal const string Source = "Tray";
    internal const string ItemPath = "/StatusNotifierItem";
    private const string MenuPath = "/MenuBar";
    private const string ItemInterface = "org.kde.StatusNotifierItem";
    private const string MenuInterface = "com.canonical.dbusmenu";
    private const string WatcherName = "org.kde.StatusNotifierWatcher";

    private readonly Lock _lock = new();
    private readonly string _serviceName = $"org.kde.StatusNotifierItem-{Environment.ProcessId}-1";
    private readonly Dictionary<int, TrayMenuItem> _itemsById = [];

    // dbusmenu ids must stay with their item across layout updates: hosts (GNOME's AppIndicator
    // extension) match items by id and only apply the properties an update carries, so an id that
    // moved from the "Floating indicator" submenu to a plain item kept its submenu and showed twice.
    private readonly Dictionary<string, int> _stableIds = [];
    private int _nextId = 1;
    private TrayState _state = new(null, "MicMute", [], false);
    private List<(int Id, TrayMenuItem Item, List<int> Children)> _layout = [];
    private uint _revision = 1;
    private bool _registered;
    private IDisposable? _watcherSubscription;

    public bool IsAvailable { get; private set; }

    /// <summary>Register with the StatusNotifierWatcher on start (off for diagnostics).</summary>
    public bool RegisterWithWatcher { get; init; } = true;

    public event Action<string, bool>? ItemInvoked;

    public event Action? Activated;

    public static async Task<bool> IsHostAvailableAsync() => await Bus.HasOwnerAsync(WatcherName).ConfigureAwait(false);

    public async Task StartAsync()
    {
        try
        {
            var connection = Bus.Session;
            connection.AddMethodHandler(new StatusNotifierHandler(this, ItemPath));
            connection.AddMethodHandler(new StatusNotifierHandler(this, MenuPath));
            await connection.RequestNameAsync(_serviceName).ConfigureAwait(false);

            _watcherSubscription = await Bus.WatchSignalAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameOwnerChanged", m =>
            {
                var reader = m.GetBodyReader();
                var name = reader.ReadString();
                reader.ReadString();
                var newOwner = reader.ReadString();
                if (name == WatcherName && newOwner.Length > 0)
                {
                    _ = RegisterAsync(); // the panel restarted
                }
            }).ConfigureAwait(false);

            if (RegisterWithWatcher)
            {
                await RegisterAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"StatusNotifierItem unavailable: {ex.Message}");
        }
    }

    private async Task RegisterAsync()
    {
        try
        {
            await Bus.CallAsync(WatcherName, "/StatusNotifierWatcher", WatcherName, "RegisterStatusNotifierItem", "s", (ref MessageWriter w) => w.WriteString(_serviceName)).ConfigureAwait(false);
            _registered = true;
            IsAvailable = true;
            Log.Info(Source, "Registered tray icon with the StatusNotifierWatcher");
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            Log.Info(Source, $"No tray host found ({ex.Message})");
        }
    }

    public void Update(TrayState state)
    {
        bool iconChanged, tooltipChanged;
        lock (_lock)
        {
            iconChanged = state.State != _state.State;
            tooltipChanged = state.Tooltip != _state.Tooltip;
            _state = state;
            RebuildLayout();
            _revision++;
        }

        if (!_registered)
        {
            return;
        }

        if (iconChanged)
        {
            Bus.EmitSignal(ItemPath, ItemInterface, "NewIcon");
        }

        if (tooltipChanged)
        {
            Bus.EmitSignal(ItemPath, ItemInterface, "NewToolTip");
        }

        Bus.EmitSignal(MenuPath, MenuInterface, "LayoutUpdated", "ui", (ref MessageWriter w) =>
        {
            w.WriteUInt32(_revision);
            w.WriteInt32(0);
        });
    }

    private string IconName => _state.State switch
    {
        MicState.Muted => "microphone-sensitivity-muted-symbolic",
        MicState.Online => "microphone-sensitivity-high-symbolic",
        _ => "audio-input-microphone-symbolic",
    };

    private void RebuildLayout()
    {
        _itemsById.Clear();
        _layout = [];
        var root = new List<int>();
        AddAll(_state.Menu, root, string.Empty);
        _layout.Insert(0, (0, new TrayMenuItem { Id = "root", Text = string.Empty }, root));

        void AddAll(IEnumerable<TrayMenuItem> items, List<int> parent, string parentKey)
        {
            var separators = 0;
            foreach (var item in items)
            {
                var key = item.IsSeparator ? $"{parentKey}/-{separators++}" : $"{parentKey}/{item.Id}";
                if (!_stableIds.TryGetValue(key, out var id))
                {
                    id = _nextId++;
                    _stableIds[key] = id;
                }

                // Alternates (Shift/Option-click) have no dbusmenu equivalent and are left out.
                var children = new List<int>();
                _itemsById[id] = item;
                parent.Add(id);
                _layout.Add((id, item, children));
                AddAll(item.Children ?? [], children, key);
            }
        }
    }

    // ------------------------------------------------------------------ DBus handlers

    internal void HandleItemMethod(MethodContext context, string? member)
    {
        switch (member)
        {
            case "Activate":
            case "SecondaryActivate": // middle click
                if (_state.ClickToggles)
                {
                    Activated?.Invoke();
                }

                ReplyEmpty(context);
                break;
            case "ContextMenu":
            case "Scroll":
                ReplyEmpty(context);
                break;
            default:
                context.ReplyUnknownMethodError();
                break;
        }
    }

    internal static void ReplyIntrospection(MethodContext context, string path)
    {
        var writer = context.CreateReplyWriter("s");
        writer.WriteString(path == ItemPath ? ItemIntrospection : MenuIntrospection);
        context.Reply(writer.CreateMessage());
    }

    private const string CommonIntrospection = """
          <interface name="org.freedesktop.DBus.Introspectable">
            <method name="Introspect"><arg name="xml" type="s" direction="out"/></method>
          </interface>
          <interface name="org.freedesktop.DBus.Properties">
            <method name="Get"><arg type="s" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="out"/></method>
            <method name="GetAll"><arg type="s" direction="in"/><arg type="a{sv}" direction="out"/></method>
          </interface>
        """;

    // Activate is deliberately not listed (the method still works). GNOME's AppIndicator extension
    // introspects the item and, when Activate is listed, holds every left click for the double-click
    // time to tell it apart from a double click, so the menu opened noticeably later than on right
    // click. Hosts that call Activate without introspecting (Plasma, waybar…) still get click-to-toggle,
    // and GNOME users toggle with a middle click (SecondaryActivate).
    private const string ItemIntrospection = $$"""
        <node>
        {{CommonIntrospection}}
          <interface name="{{ItemInterface}}">
            <method name="ContextMenu"><arg name="x" type="i" direction="in"/><arg name="y" type="i" direction="in"/></method>
            <method name="SecondaryActivate"><arg name="x" type="i" direction="in"/><arg name="y" type="i" direction="in"/></method>
            <method name="Scroll"><arg name="delta" type="i" direction="in"/><arg name="orientation" type="s" direction="in"/></method>
            <property name="Category" type="s" access="read"/>
            <property name="Id" type="s" access="read"/>
            <property name="Title" type="s" access="read"/>
            <property name="Status" type="s" access="read"/>
            <property name="WindowId" type="i" access="read"/>
            <property name="IconName" type="s" access="read"/>
            <property name="IconThemePath" type="s" access="read"/>
            <property name="OverlayIconName" type="s" access="read"/>
            <property name="AttentionIconName" type="s" access="read"/>
            <property name="ToolTip" type="(sa(iiay)ss)" access="read"/>
            <property name="ItemIsMenu" type="b" access="read"/>
            <property name="Menu" type="o" access="read"/>
            <signal name="NewIcon"/>
            <signal name="NewToolTip"/>
          </interface>
        </node>
        """;

    private const string MenuIntrospection = $$"""
        <node>
        {{CommonIntrospection}}
          <interface name="{{MenuInterface}}">
            <method name="GetLayout"><arg type="i" direction="in"/><arg type="i" direction="in"/><arg type="as" direction="in"/><arg type="u" direction="out"/><arg type="(ia{sv}av)" direction="out"/></method>
            <method name="GetGroupProperties"><arg type="ai" direction="in"/><arg type="as" direction="in"/><arg type="a(ia{sv})" direction="out"/></method>
            <method name="GetProperty"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="out"/></method>
            <method name="Event"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="in"/><arg type="u" direction="in"/></method>
            <method name="EventGroup"><arg type="a(isvu)" direction="in"/><arg type="ai" direction="out"/></method>
            <method name="AboutToShow"><arg type="i" direction="in"/><arg type="b" direction="out"/></method>
            <method name="AboutToShowGroup"><arg type="ai" direction="in"/><arg type="ai" direction="out"/><arg type="ai" direction="out"/></method>
            <property name="Version" type="u" access="read"/>
            <property name="TextDirection" type="s" access="read"/>
            <property name="Status" type="s" access="read"/>
            <property name="IconThemePath" type="as" access="read"/>
            <signal name="LayoutUpdated"><arg type="u"/><arg type="i"/></signal>
            <signal name="ItemsPropertiesUpdated"><arg type="a(ia{sv})"/><arg type="a(ias)"/></signal>
          </interface>
        </node>
        """;

    private static void ReplyEmpty(MethodContext context)
    {
        if (context.NoReplyExpected)
        {
            return;
        }

        var writer = context.CreateReplyWriter(null);
        context.Reply(writer.CreateMessage());
    }

    internal void ReplyProperty(MethodContext context, string @interface, string name)
    {
        var writer = context.CreateReplyWriter("v");
        lock (_lock)
        {
            WriteProperty(ref writer, @interface, name);
        }

        context.Reply(writer.CreateMessage());
    }

    internal void ReplyAllProperties(MethodContext context, string @interface)
    {
        var names = @interface == ItemInterface
            ? new[] { "Category", "Id", "Title", "Status", "WindowId", "IconName", "IconThemePath", "OverlayIconName", "AttentionIconName", "ToolTip", "ItemIsMenu", "Menu" }
            : ["Version", "TextDirection", "Status", "IconThemePath"];
        var writer = context.CreateReplyWriter("a{sv}");
        var dict = writer.WriteDictionaryStart();
        lock (_lock)
        {
            foreach (var name in names)
            {
                writer.WriteDictionaryEntryStart();
                writer.WriteString(name);
                WriteProperty(ref writer, @interface, name);
            }
        }
        writer.WriteDictionaryEnd(dict);
        context.Reply(writer.CreateMessage());
    }

    private void WriteProperty(ref MessageWriter w, string @interface, string name)
    {
        if (@interface == MenuInterface)
        {
            switch (name)
            {
                case "Version": w.WriteVariantUInt32(3); return;
                case "TextDirection": w.WriteVariantString("ltr"); return;
                case "Status": w.WriteVariantString("normal"); return;
                default: w.WriteSignature("as"); w.WriteArray(Array.Empty<string>()); return;
            }
        }

        switch (name)
        {
            case "Category": w.WriteVariantString("Hardware"); break;
            case "Id": w.WriteVariantString("micmute"); break;
            case "Title": w.WriteVariantString("MicMute"); break;
            case "Status": w.WriteVariantString("Active"); break;
            case "WindowId": w.WriteVariantInt32(0); break;
            case "IconName": w.WriteVariantString(IconName); break;
            case "IconThemePath":
            case "OverlayIconName":
            case "AttentionIconName": w.WriteVariantString(string.Empty); break;
            case "ItemIsMenu": w.WriteVariantBool(!_state.ClickToggles); break;
            case "Menu": w.WriteVariantObjectPath(MenuPath); break;
            case "ToolTip":
                w.WriteSignature("(sa(iiay)ss)");
                w.WriteStructureStart();
                w.WriteString(IconName);
                w.WriteArrayEnd(w.WriteArrayStart(DBusType.Struct));
                w.WriteString("MicMute");
                w.WriteString(_state.Tooltip);
                break;
            case "IconPixmap":
            case "OverlayIconPixmap":
            case "AttentionIconPixmap":
                w.WriteSignature("a(iiay)");
                w.WriteArrayEnd(w.WriteArrayStart(DBusType.Struct));
                break;
            default:
                w.WriteVariantString(string.Empty);
                break;
        }
    }

    internal void HandleMenuMethod(MethodContext context, string? member)
    {
        var reader = context.Request.GetBodyReader();
        switch (member)
        {
            case "GetLayout":
                {
                    var parentId = reader.ReadInt32();
                    var depth = reader.ReadInt32();
                    var writer = context.CreateReplyWriter("u(ia{sv}av)");
                    lock (_lock)
                    {
                        writer.WriteUInt32(_revision);
                        WriteLayoutItem(ref writer, parentId, depth);
                    }
                    context.Reply(writer.CreateMessage());
                    break;
                }
            case "GetGroupProperties":
                {
                    var ids = reader.ReadArrayOfInt32();
                    var writer = context.CreateReplyWriter("a(ia{sv})");
                    var array = writer.WriteArrayStart(DBusType.Struct);
                    lock (_lock)
                    {
                        foreach (var id in ids.Length == 0 ? [.. _itemsById.Keys] : ids)
                        {
                            if (!_itemsById.TryGetValue(id, out var item))
                            {
                                continue;
                            }

                            writer.WriteStructureStart();
                            writer.WriteInt32(id);
                            WriteItemProperties(ref writer, item);
                        }
                    }
                    writer.WriteArrayEnd(array);
                    context.Reply(writer.CreateMessage());
                    break;
                }
            case "GetProperty":
                {
                    var id = reader.ReadInt32();
                    var name = reader.ReadString();
                    var writer = context.CreateReplyWriter("v");
                    lock (_lock)
                    {
                        if (_itemsById.TryGetValue(id, out var item) && name == "label")
                        {
                            writer.WriteVariantString(item.Text);
                        }
                        else
                        {
                            writer.WriteVariantString(string.Empty);
                        }
                    }
                    context.Reply(writer.CreateMessage());
                    break;
                }
            case "Event":
                {
                    var id = reader.ReadInt32();
                    var eventId = reader.ReadString();
                    OnMenuEvent(id, eventId);
                    ReplyEmpty(context);
                    break;
                }
            case "EventGroup":
                {
                    var end = reader.ReadArrayStart(DBusType.Struct);
                    while (reader.HasNext(end))
                    {
                        reader.AlignStruct();
                        var id = reader.ReadInt32();
                        var eventId = reader.ReadString();
                        reader.ReadVariantValue();
                        reader.ReadUInt32();
                        OnMenuEvent(id, eventId);
                    }
                    var writer = context.CreateReplyWriter("ai");
                    writer.WriteArray(Array.Empty<int>());
                    context.Reply(writer.CreateMessage());
                    break;
                }
            case "AboutToShow":
                {
                    var writer = context.CreateReplyWriter("b");
                    writer.WriteBool(false);
                    context.Reply(writer.CreateMessage());
                    break;
                }
            case "AboutToShowGroup":
                {
                    var writer = context.CreateReplyWriter("aiai");
                    writer.WriteArray(Array.Empty<int>());
                    writer.WriteArray(Array.Empty<int>());
                    context.Reply(writer.CreateMessage());
                    break;
                }
            default:
                context.ReplyUnknownMethodError();
                break;
        }
    }

    private void OnMenuEvent(int id, string eventId)
    {
        if (eventId != "clicked")
        {
            return;
        }

        TrayMenuItem? item;
        lock (_lock)
        {
            if (!_itemsById.TryGetValue(id, out item))
            {
                return;
            }
        }
        if (item.Children is { Count: > 0 } || item.IsSeparator)
        {
            return;
        }

        ItemInvoked?.Invoke(item.Id, false);
    }

    private void WriteLayoutItem(ref MessageWriter w, int id, int depth)
    {
        var entry = _layout.FirstOrDefault(l => l.Id == id);
        w.WriteStructureStart();
        w.WriteInt32(id);
        if (id == 0)
        {
            var dict = w.WriteDictionaryStart();
            w.WriteDictionaryEntryStart();
            w.WriteString("children-display");
            w.WriteVariantString("submenu");
            w.WriteDictionaryEnd(dict);
        }
        else
        {
            WriteItemProperties(ref w, entry.Item);
        }

        var children = w.WriteArrayStart(DBusType.Variant);
        if (depth != 0 && entry.Children is not null)
        {
            foreach (var childId in entry.Children)
            {
                w.WriteSignature("(ia{sv}av)");
                WriteLayoutItem(ref w, childId, depth < 0 ? -1 : depth - 1);
            }
        }
        w.WriteArrayEnd(children);
    }

    private static void WriteItemProperties(ref MessageWriter w, TrayMenuItem item)
    {
        var dict = w.WriteDictionaryStart();
        if (item.IsSeparator)
        {
            w.WriteDictionaryEntryStart();
            w.WriteString("type");
            w.WriteVariantString("separator");
        }
        else
        {
            w.WriteDictionaryEntryStart();
            w.WriteString("label");
            w.WriteVariantString(item.Text.Replace("_", "__", StringComparison.Ordinal));
            w.WriteDictionaryEntryStart();
            w.WriteString("enabled");
            w.WriteVariantBool(item.Enabled);
            if (item.Checked is { } isChecked)
            {
                w.WriteDictionaryEntryStart();
                w.WriteString("toggle-type");
                w.WriteVariantString(item.Radio ? "radio" : "checkmark");
                w.WriteDictionaryEntryStart();
                w.WriteString("toggle-state");
                w.WriteVariantInt32(isChecked ? 1 : 0);
            }
            if (item.Children is { Count: > 0 })
            {
                w.WriteDictionaryEntryStart();
                w.WriteString("children-display");
                w.WriteVariantString("submenu");
            }
        }
        w.WriteDictionaryEnd(dict);
    }

    public void Dispose()
    {
        _watcherSubscription?.Dispose();
        if (_registered)
        {
            _ = Bus.Session.ReleaseNameAsync(_serviceName).ContinueWith(_ => { });
        }
    }
}