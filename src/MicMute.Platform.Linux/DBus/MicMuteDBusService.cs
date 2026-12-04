using MicMute.Core.Commands;
using MicMute.Core.Diagnostics;
using System.Text.Json;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.DBus;

/// <summary>
/// MicMute's own session-bus service (io.github.SaifAqqad.MicMute): the CLI command set for scripts,
/// Stream Deck plugins and desktop keybindings, a State property and StateChanged signal, plus the
/// internal Desktop interface the KWin script and GNOME Shell extension report windows through.
/// </summary>
public sealed class MicMuteDBusService
{
    public const string ServiceName = "io.github.SaifAqqad.MicMute";
    public const string ObjectPath = "/io/github/SaifAqqad/MicMute";
    public const string Interface = "io.github.SaifAqqad.MicMute";
    public const string DesktopInterface = "io.github.SaifAqqad.MicMute.Desktop";

    private const string Introspection = """
        <node>
          <interface name="io.github.SaifAqqad.MicMute">
            <method name="Execute"><arg type="as" name="args" direction="in"/><arg type="i" name="exitCode" direction="out"/><arg type="s" name="output" direction="out"/></method>
            <method name="Toggle"><arg type="as" name="mics" direction="in"/></method>
            <method name="Mute"><arg type="as" name="mics" direction="in"/></method>
            <method name="Unmute"><arg type="as" name="mics" direction="in"/></method>
            <method name="PttPress"><arg type="as" name="mics" direction="in"/></method>
            <method name="PttRelease"><arg type="as" name="mics" direction="in"/></method>
            <method name="SetProfile"><arg type="s" name="name" direction="in"/></method>
            <method name="ShowOsd"><arg type="s" name="text" direction="in"/><arg type="s" name="state" direction="in"/></method>
            <method name="OverlayCommand"><arg type="s" name="command" direction="in"/></method>
            <method name="PauseHotkeys"><arg type="b" name="paused" direction="in"/></method>
            <method name="OpenSettings"><arg type="s" name="page" direction="in"/></method>
            <method name="Reload"/>
            <method name="Quit"/>
            <property name="State" type="s" access="read"/>
            <property name="Muted" type="b" access="read"/>
            <property name="ActiveProfile" type="s" access="read"/>
            <property name="Profiles" type="as" access="read"/>
            <property name="Status" type="s" access="read"/>
            <signal name="StateChanged"><arg type="s" name="state"/><arg type="s" name="profile"/></signal>
          </interface>
          <interface name="io.github.SaifAqqad.MicMute.Desktop">
            <method name="DesktopUpdate"><arg type="s" name="json" direction="in"/></method>
          </interface>
        </node>
        """;

    private readonly Func<CommandRequest, CommandResponse> _execute;
    private readonly Func<StatusSnapshot> _status;
    private string _lastState = string.Empty;
    private string _lastProfile = string.Empty;

    /// <param name="execute">Runs a command on the core thread and returns its response.</param>
    /// <param name="status">Current status (core thread-safe snapshot).</param>
    public MicMuteDBusService(Func<CommandRequest, CommandResponse> execute, Func<StatusSnapshot> status)
    {
        _execute = execute;
        _status = status;
    }

    /// <summary>Window/focus updates from the KWin script or GNOME Shell extension (JSON).</summary>
    public event Action<JsonDocument>? DesktopUpdate;

    public async Task StartAsync()
    {
        try
        {
            Bus.Session.AddMethodHandler(new MicMuteDBusHandler(this));
            // Never take the name over: the default options replace the current owner without
            // queueing it, so a second process (e.g. one started with another XDG_RUNTIME_DIR, which
            // the single-instance socket doesn't see) would leave the running instance cut off from
            // the GNOME extension's window updates for good.
            if (!await Bus.Session.TryRequestNameAsync(ServiceName, RequestNameOptions.None).ConfigureAwait(false))
            {
                Log.Warn("DBus", $"{ServiceName} is owned by another MicMute process; desktop integration stays with it");
                return;
            }

            Log.Info("DBus", $"Exported {ServiceName}");
        }
        catch (Exception ex)
        {
            Log.Warn("DBus", $"Can't export {ServiceName}: {ex.Message}");
        }
    }

    /// <summary>Call after any state change; emits StateChanged when the aggregate state or profile changed.</summary>
    public void NotifyStatus(StatusSnapshot status)
    {
        if (status.State == _lastState && status.Profile == _lastProfile)
        {
            return;
        }

        _lastState = status.State;
        _lastProfile = status.Profile;
        try
        {
            Bus.EmitSignal(ObjectPath, Interface, "StateChanged", "ss", (ref MessageWriter w) =>
            {
                w.WriteString(status.State);
                w.WriteString(status.Profile);
            });
        }
        catch (Exception ex)
        {
            Log.Debug("DBus", $"StateChanged not sent: {ex.Message}");
        }
    }

    internal void Handle(MethodContext context)
    {
        var request = context.Request;
        var member = request.MemberAsString;
        var reader = request.GetBodyReader();

        switch (request.InterfaceAsString)
        {
            case "org.freedesktop.DBus.Introspectable":
                {
                    var writer = context.CreateReplyWriter("s");
                    writer.WriteString(Introspection);
                    context.Reply(writer.CreateMessage());
                    return;
                }
            case "org.freedesktop.DBus.Properties":
                HandleProperties(context, member, reader);
                return;
            case DesktopInterface when member == "DesktopUpdate":
                {
                    var json = reader.ReadString();
                    try
                    {
                        var doc = JsonDocument.Parse(json);
                        DesktopUpdate?.Invoke(doc);
                    }
                    catch (JsonException ex)
                    {
                        Log.Debug("DBus", $"Bad desktop update: {ex.Message}");
                    }
                    ReplyEmpty(context);
                    return;
                }
        }

        CommandRequest? command = member switch
        {
            "Execute" => CommandLineParser.Parse(reader.ReadArrayOfString()).Command,
            "Toggle" => Mics("toggle", reader.ReadArrayOfString()),
            "Mute" => Mics("mute", reader.ReadArrayOfString()),
            "Unmute" => Mics("unmute", reader.ReadArrayOfString()),
            "PttPress" => Mics("ptt", reader.ReadArrayOfString(), "press"),
            "PttRelease" => Mics("ptt", reader.ReadArrayOfString(), "release"),
            "SetProfile" => new CommandRequest { Words = ["profile", reader.ReadString()] },
            "ShowOsd" => Osd(reader.ReadString(), reader.ReadString()),
            "OverlayCommand" => new CommandRequest { Words = ["overlay", reader.ReadString()] },
            "PauseHotkeys" => new CommandRequest { Words = ["hotkeys", reader.ReadBool() ? "pause" : "resume"] },
            "OpenSettings" => Page(reader.ReadString()),
            "Reload" => new CommandRequest { Words = ["reload"] },
            "Quit" => new CommandRequest { Words = ["quit"] },
            _ => null,
        };

        if (command is null)
        {
            if (member == "Execute")
            {
                context.ReplyError("org.freedesktop.DBus.Error.InvalidArgs", "No command given. Example: [\"toggle\", \"--mic\", \"1\"]");
                return;
            }
            context.ReplyUnknownMethodError();
            return;
        }

        var response = _execute(command);
        if (member == "Execute")
        {
            var writer = context.CreateReplyWriter("is");
            writer.WriteInt32(response.ExitCode);
            writer.WriteString(response.Output ?? response.Error ?? string.Empty);
            context.Reply(writer.CreateMessage());
            return;
        }
        if (response.ExitCode != 0 && response.Error is not null)
        {
            context.ReplyError("io.github.SaifAqqad.MicMute.Error", response.Error);
            return;
        }
        ReplyEmpty(context);
    }

    private static CommandRequest Mics(string verb, string[] mics, string? word = null)
    {
        var request = new CommandRequest { Words = word is null ? [verb] : [verb, word] };
        if (mics.Length > 0)
        {
            request.Options["mic"] = [.. mics];
        }

        return request;
    }

    private static CommandRequest Osd(string text, string state)
    {
        var request = new CommandRequest { Words = ["osd", text] };
        request.Options["state"] = [state];
        return request;
    }

    private static CommandRequest Page(string page)
    {
        var request = new CommandRequest { Words = ["settings"] };
        if (page.Length > 0)
        {
            request.Options["page"] = [page];
        }

        return request;
    }

    private void HandleProperties(MethodContext context, string? member, Reader reader)
    {
        var iface = reader.ReadString();
        var status = _status();
        if (member == "Get")
        {
            var name = reader.ReadString();
            var writer = context.CreateReplyWriter("v");
            WriteProperty(ref writer, name, status);
            context.Reply(writer.CreateMessage());
            return;
        }
        if (member == "GetAll")
        {
            var writer = context.CreateReplyWriter("a{sv}");
            var dict = writer.WriteDictionaryStart();
            if (iface == Interface)
            {
                foreach (var name in new[] { "State", "Muted", "ActiveProfile", "Profiles", "Status" })
                {
                    writer.WriteDictionaryEntryStart();
                    writer.WriteString(name);
                    WriteProperty(ref writer, name, status);
                }
            }
            writer.WriteDictionaryEnd(dict);
            context.Reply(writer.CreateMessage());
            return;
        }
        context.ReplyUnknownMethodError();
    }

    private static void WriteProperty(ref MessageWriter w, string name, StatusSnapshot status)
    {
        switch (name)
        {
            case "State": w.WriteVariantString(status.State); break;
            case "Muted": w.WriteVariantBool(status.State == "muted"); break;
            case "ActiveProfile": w.WriteVariantString(status.Profile); break;
            case "Profiles": w.WriteSignature("as"); w.WriteArray(status.Profiles.ToArray()); break;
            default: w.WriteVariantString(JsonSerializer.Serialize(status, CommandJsonContext.Default.StatusSnapshot)); break;
        }
    }

    private static void ReplyEmpty(MethodContext context)
    {
        if (context.NoReplyExpected)
        {
            return;
        }

        var writer = context.CreateReplyWriter(null);
        context.Reply(writer.CreateMessage());
    }
}