using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MicMute.Core.Ipc;

/// <summary>
/// Single-instance control channel: a named pipe on Windows, a Unix domain socket on macOS/Linux.
/// Protocol: one JSON <see cref="CommandRequest"/> line in, one or more JSON <see cref="CommandResponse"/>
/// lines out ("status --watch" and "logs --follow" stream until the client disconnects).
/// </summary>
public static class ControlChannel
{
    public static Stream Connect(AppPaths paths, TimeSpan timeout)
    {
        if (OperatingSystem.IsWindows())
        {
            var pipe = new NamedPipeClientStream(".", AppPaths.ControlPipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            pipe.Connect((int)timeout.TotalMilliseconds);
            return pipe;
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Connect(new UnixDomainSocketEndPoint(paths.ControlSocket));
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public static bool TryConnect(AppPaths paths, TimeSpan timeout, out Stream? stream)
    {
        try
        {
            stream = Connect(paths, timeout);
            return true;
        }
        catch (Exception ex) when (ex is IOException or SocketException or TimeoutException or UnauthorizedAccessException)
        {
            stream = null;
            return false;
        }
    }

    /// <summary>Sends a command and yields each response line (more than one for streaming commands).</summary>
    public static async IAsyncEnumerable<CommandResponse> SendAsync(Stream stream, CommandRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
        await writer.WriteLineAsync(JsonSerializer.Serialize(request, CommandJsonContext.Default.CommandRequest).AsMemory(), cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            var response = JsonSerializer.Deserialize(line, CommandJsonContext.Default.CommandResponse);
            if (response is not null)
            {
                yield return response;
            }
        }
    }
}