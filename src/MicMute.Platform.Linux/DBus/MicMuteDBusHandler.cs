using System.Text.Json;
using MicMute.Core.Commands;
using MicMute.Core.Diagnostics;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.DBus;

internal sealed class MicMuteDBusHandler(MicMuteDBusService service) : IPathMethodHandler
{
    public string Path => MicMuteDBusService.ObjectPath;

    public bool HandlesChildPaths => false;

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        try
        {
            service.Handle(context);
        }
        catch (Exception ex)
        {
            context.ReplyError("org.freedesktop.DBus.Error.Failed", ex.Message);
        }
        return default;
    }
}
