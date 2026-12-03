using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.DBus;

/// <summary>Small helpers around Tmds.DBus.Protocol's low-level API.</summary>
/// <summary>Writes a message body. MessageWriter is a mutable ref struct, so it must be passed by ref.</summary>
internal delegate void BodyWriter(ref MessageWriter writer);

internal static class Bus
{
    private static readonly Lazy<DBusConnection> s_session = new(() =>
    {
        // Our own (non-autoconnect) connection: exporting objects and owning names isn't allowed on
        // the shared DBusConnection.Session.
        var address = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS")
            ?? $"unix:path={Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR")}/bus";
        var connection = new DBusConnection(address);
        connection.ConnectAsync().AsTask().GetAwaiter().GetResult();
        return connection;
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    public static DBusConnection Session => s_session.Value;

    public static string UniqueName => Session.UniqueName ?? string.Empty;

    /// <summary>Calls a method whose reply we ignore (or only need to succeed).</summary>
    public static Task CallAsync(string destination, string path, string @interface, string member, string? signature = null, BodyWriter? body = null)
    {
        var writer = Session.GetMessageWriter();
        try
        {
            writer.WriteMethodCallHeader(destination, path, @interface, member, signature, MessageFlags.None);
            body?.Invoke(ref writer);
            return Session.CallMethodAsync(writer.CreateMessage());
        }
        finally
        {
            writer.Dispose();
        }
    }

    public static Task<T> CallAsync<T>(string destination, string path, string @interface, string member, string? signature, BodyWriter? body, Func<Message, T> read)
    {
        var writer = Session.GetMessageWriter();
        try
        {
            writer.WriteMethodCallHeader(destination, path, @interface, member, signature, MessageFlags.None);
            body?.Invoke(ref writer);
            return Session.CallMethodAsync(writer.CreateMessage(), static (message, state) => ((Func<Message, T>)state!)(message), read);
        }
        finally
        {
            writer.Dispose();
        }
    }

    /// <summary>Reads one property via org.freedesktop.DBus.Properties.Get.</summary>
    public static Task<VariantValue> GetPropertyAsync(string destination, string path, string @interface, string property) =>
        CallAsync(destination, path, "org.freedesktop.DBus.Properties", "Get", "ss", (ref MessageWriter w) =>
        {
            w.WriteString(@interface);
            w.WriteString(property);
        }, m => m.GetBodyReader().ReadVariantValue());

    public static async Task<bool> HasOwnerAsync(string name)
    {
        try
        {
            return await CallAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s",
                (ref MessageWriter w) => w.WriteString(name), m => m.GetBodyReader().ReadBool()).ConfigureAwait(false);
        }
        catch
        {
            return false;
        }
    }

    public static void EmitSignal(string path, string @interface, string member, string? signature = null, BodyWriter? body = null)
    {
        var writer = Session.GetMessageWriter();
        try
        {
            writer.WriteSignalHeader(null, path, @interface, member, signature);
            body?.Invoke(ref writer);
            Session.TrySendMessage(writer.CreateMessage());
        }
        finally
        {
            writer.Dispose();
        }
    }

#pragma warning disable CS0618 // the callback overload is the simplest fit for fire-and-forget signal handlers
    public static ValueTask<IDisposable> WatchSignalAsync(string? sender, string path, string @interface, string member, Action<Message> handler) =>
        Session.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Sender = sender, Path = path, Interface = @interface, Member = member },
            static (message, state) => { ((Action<Message>)state!)(message); return true; },
            static (Exception? ex, bool _, object? _, object? _) => { },
            handler, null, emitOnCapturedContext: false, ObserverFlags.None);
#pragma warning restore CS0618

    /// <summary>Writes an a{sv} dictionary.</summary>
    public static void WriteOptions(ref MessageWriter writer, params (string Key, VariantValue Value)[] entries)
    {
        var dict = writer.WriteDictionaryStart();
        foreach (var (key, value) in entries)
        {
            writer.WriteDictionaryEntryStart();
            writer.WriteString(key);
            writer.WriteVariant(value);
        }
        writer.WriteDictionaryEnd(dict);
    }

    /// <summary>Portal request path: /org/freedesktop/portal/desktop/request/SENDER/TOKEN.</summary>
    public static string PortalRequestPath(string token) =>
        $"/org/freedesktop/portal/desktop/request/{UniqueName.TrimStart(':').Replace('.', '_')}/{token}";
}
