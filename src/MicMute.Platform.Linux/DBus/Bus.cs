using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.DBus;

/// <summary>Small helpers around Tmds.DBus.Protocol's low-level API.</summary>
internal static class Bus
{
    public static DBusConnection Session => DBusConnection.Session;

    public static string UniqueName => Session.UniqueName ?? string.Empty;

    /// <summary>Calls a method whose reply we ignore (or only need to succeed).</summary>
    public static Task CallAsync(string destination, string path, string @interface, string member, string? signature = null, Action<MessageWriter>? body = null)
    {
        using var writer = Session.GetMessageWriter();
        writer.WriteMethodCallHeader(destination, path, @interface, member, signature, MessageFlags.None);
        body?.Invoke(writer);
        return Session.CallMethodAsync(writer.CreateMessage());
    }

    public static Task<T> CallAsync<T>(string destination, string path, string @interface, string member, string? signature, Action<MessageWriter>? body, Func<Message, T> read)
    {
        using var writer = Session.GetMessageWriter();
        writer.WriteMethodCallHeader(destination, path, @interface, member, signature, MessageFlags.None);
        body?.Invoke(writer);
        return Session.CallMethodAsync(writer.CreateMessage(), static (message, state) => ((Func<Message, T>)state!)(message), read);
    }

    /// <summary>Reads one property via org.freedesktop.DBus.Properties.Get.</summary>
    public static Task<VariantValue> GetPropertyAsync(string destination, string path, string @interface, string property) =>
        CallAsync(destination, path, "org.freedesktop.DBus.Properties", "Get", "ss", w =>
        {
            w.WriteString(@interface);
            w.WriteString(property);
        }, m => m.GetBodyReader().ReadVariantValue());

    public static async Task<bool> HasOwnerAsync(string name)
    {
        try
        {
            return await CallAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s",
                w => w.WriteString(name), m => m.GetBodyReader().ReadBool()).ConfigureAwait(false);
        }
        catch
        {
            return false;
        }
    }

    public static void EmitSignal(string path, string @interface, string member, string? signature = null, Action<MessageWriter>? body = null)
    {
        using var writer = Session.GetMessageWriter();
        writer.WriteSignalHeader(null, path, @interface, member, signature);
        body?.Invoke(writer);
        Session.TrySendMessage(writer.CreateMessage());
    }

    public static ValueTask<IDisposable> WatchSignalAsync(string? sender, string path, string @interface, string member, Action<Message> handler) =>
        Session.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Sender = sender, Path = path, Interface = @interface, Member = member },
            static (message, state) => { ((Action<Message>)state!)(message); return true; },
            static (Exception? ex, bool _, object? _, object? _) => { },
            handler, null, emitOnCapturedContext: false, ObserverFlags.None);

    /// <summary>Writes an a{sv} dictionary.</summary>
    public static void WriteOptions(MessageWriter writer, params (string Key, VariantValue Value)[] entries)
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
