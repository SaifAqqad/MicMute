using MicMute.Core.Diagnostics;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

internal sealed class StatusNotifierHandler(StatusNotifierTray tray, string path) : IPathMethodHandler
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

            if (iface == "org.freedesktop.DBus.Introspectable" && member == "Introspect")
            {
                StatusNotifierTray.ReplyIntrospection(context, path);
            }
            else if (iface == "org.freedesktop.DBus.Properties")
            {
                var reader = request.GetBodyReader();
                var targetInterface = reader.ReadString();
                if (member == "Get")
                {
                    tray.ReplyProperty(context, targetInterface, reader.ReadString());
                }
                else if (member == "GetAll")
                {
                    tray.ReplyAllProperties(context, targetInterface);
                }
                else
                {
                    context.ReplyUnknownMethodError();
                }
            }
            else if (path == StatusNotifierTray.ItemPath)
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
            Log.Warn(StatusNotifierTray.Source, $"DBus method failed: {ex}");
            context.ReplyError("org.freedesktop.DBus.Error.Failed", ex.Message);
        }
        return default;
    }
}