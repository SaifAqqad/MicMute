using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Desktop;

/// <summary>
/// Tray icon via the StatusNotifierItem spec + com.canonical.dbusmenu (KDE Plasma, Cinnamon/Xfce
/// through xapp-sn-watcher, GNOME with the AppIndicator extension, waybar, …). Icons use the
/// freedesktop icon theme so they match Breeze/Adwaita/Mint-Y.
/// </summary>
public sealed class StatusNotifierTray : ITrayService
{
    private const string Source = "Tray";
    private const string ItemPath = "/StatusNotifierItem";
    private const string MenuPath = "/MenuBar";
    private const string ItemInterface = "org.kde.StatusNotifierItem";
    private const string MenuInterface = "com.canonical.dbusmenu";
    private const string WatcherName = "org.kde.StatusNotifierWatcher";

    private readonly Lock _lock = new();
    private readonly string _serviceName = $"org.kde.StatusNotifierItem-{Environment.ProcessId}-1";
    private readonly Dictionary<int, TrayMenuItem> _itemsById = [];
    private TrayState _state = new(null, "MicMute", [], false);
    private List<(int Id, TrayMenuItem Item, List<int> Children)> _layout = [];
    private uint _revision = 1;
    private bool _registered;
    private IDisposable? _watcherSubscription;

    public bool IsAvailable { get; private set; }

    /// <summary>Register with the StatusNotifierWatcher on start (off for diagnostics).</summary>
    public bool RegisterWithWatcher { get; init; } = true;

    /// <summary>Holding Shift isn't observable through dbusmenu, so alternates are added as extra items.</summary>
    public bool ShowAlternatesAsItems { get; init; } = true;

    public event Action<string, bool>? ItemInvoked;

    public event Action? Activated;

    public static async Task<bool> IsHostAvailableAsync() => await Bus.HasOwnerAsync(WatcherName).ConfigureAwait(false);

    public async Task StartAsync()
    {
        try
        {
            var connection = Bus.Session;
            connection.AddMethodHandler(new Handler(this, ItemPath));
            connection.AddMethodHandler(new Handler(this, MenuPath));
            await connection.RequestNameAsync(_serviceName).ConfigureAwait(false);

            _watcherSubscription = await Bus.WatchSignalAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameOwnerChanged", m =>
            {
                var reader = m.GetBodyReader();
                var name = reader.ReadString();
                reader.ReadString();
                var newOwner = reader.ReadString();
                if (name == WatcherName && newOwner.Length > 0)
                    _ = RegisterAsync(); // the panel restarted
            }).ConfigureAwait(false);

            if (RegisterWithWatcher)
                await RegisterAsync().ConfigureAwait(false);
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
            return;
        if (iconChanged)
            Bus.EmitSignal(ItemPath, ItemInterface, "NewIcon");
        if (tooltipChanged)
            Bus.EmitSignal(ItemPath, ItemInterface, "NewToolTip");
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
        var nextId = 1;
        var root = new List<int>();
        foreach (var item in _state.Menu)
            Add(item, root);
        _layout.Insert(0, (0, new TrayMenuItem { Id = "root", Text = string.Empty }, root));

        int Add(TrayMenuItem item, List<int> parent)
        {
            var id = nextId++;
            var children = new List<int>();
            _itemsById[id] = item;
            parent.Add(id);
            _layout.Add((id, item, children));
            foreach (var child in item.Children ?? [])
                Add(child, children);
            if (ShowAlternatesAsItems && item.Alternate is { } alternate)
                Add(alternate, parent);
            return id;
        }
    }

    // ------------------------------------------------------------------ DBus handlers

    private sealed class Handler(StatusNotifierTray tray, string path) : IPathMethodHandler
    {
        public string Path => path;

        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            try
            {
                var request = context.Request;
                var iface = request.InterfaceAsString;
                var member = request.MemberAsString;

                if (iface == "org.freedesktop.DBus.Properties")
                {
                    var reader = request.GetBodyReader();
                    var targetInterface = reader.ReadString();
                    if (member == "Get")
                        tray.ReplyProperty(context, targetInterface, reader.ReadString());
                    else if (member == "GetAll")
                        tray.ReplyAllProperties(context, targetInterface);
                    else
                        context.ReplyUnknownMethodError();
                }
                else if (path == ItemPath)
                {
                    tray.HandleItemMethod(context, member);
                }
                else
                {
                    tray.HandleMenuMethod(context, member);
                }
            }
            catch (Exception ex)
            {
                Log.Warn(Source, $"DBus method failed: {ex}");
                context.ReplyError("org.freedesktop.DBus.Error.Failed", ex.Message);
            }
            return default;
        }
    }

    private void HandleItemMethod(MethodContext context, string? member)
    {
        switch (member)
        {
            case "Activate":
                if (_state.ClickToggles)
                    Activated?.Invoke();
                ReplyEmpty(context);
                break;
            case "SecondaryActivate":
            case "ContextMenu":
            case "Scroll":
                ReplyEmpty(context);
                break;
            default:
                context.ReplyUnknownMethodError();
                break;
        }
    }

    private static void ReplyEmpty(MethodContext context)
    {
        if (context.NoReplyExpected)
            return;
        var writer = context.CreateReplyWriter(null);
        context.Reply(writer.CreateMessage());
    }

    private void ReplyProperty(MethodContext context, string @interface, string name)
    {
        var writer = context.CreateReplyWriter("v");
        lock (_lock)
            WriteProperty(ref writer, @interface, name);
        context.Reply(writer.CreateMessage());
    }

    private void ReplyAllProperties(MethodContext context, string @interface)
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

    private void HandleMenuMethod(MethodContext context, string? member)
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
                            continue;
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
                        writer.WriteVariantString(item.Text);
                    else
                        writer.WriteVariantString(string.Empty);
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
            return;
        TrayMenuItem? item;
        bool alternate;
        lock (_lock)
        {
            if (!_itemsById.TryGetValue(id, out item))
                return;
            alternate = _state.Menu.Any(m => ReferenceEquals(m.Alternate, item));
        }
        if (item.Children is { Count: > 0 } || item.IsSeparator)
            return;
        ItemInvoked?.Invoke(item.Id, alternate);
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
            _ = Bus.Session.ReleaseNameAsync(_serviceName).ContinueWith(_ => { });
    }
}
