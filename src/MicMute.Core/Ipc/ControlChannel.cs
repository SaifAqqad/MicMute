using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;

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
                yield return response;
        }
    }
}

/// <summary>Accepts control connections and hands commands to a handler.</summary>
public sealed class ControlServer : IDisposable
{
    private const string Source = "Control";
    private readonly AppPaths _paths;
    private readonly Func<CommandRequest, CancellationToken, IAsyncEnumerable<CommandResponse>> _handler;
    private readonly CancellationTokenSource _cts = new();
    private Socket? _listener;

    /// <param name="handler">Produces one or more responses per request (streaming for watch/follow).</param>
    public ControlServer(AppPaths paths, Func<CommandRequest, CancellationToken, IAsyncEnumerable<CommandResponse>> handler)
    {
        _paths = paths;
        _handler = handler;
    }

    /// <summary>Starts listening. Returns false if another instance already owns the channel.</summary>
    public bool Start()
    {
        if (ControlChannel.TryConnect(_paths, TimeSpan.FromMilliseconds(200), out var existing))
        {
            existing!.Dispose();
            return false;
        }

        if (OperatingSystem.IsWindows())
        {
            _ = Task.Run(AcceptPipesAsync);
            return true;
        }

        Directory.CreateDirectory(_paths.RuntimeDirectory);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(_paths.RuntimeDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (File.Exists(_paths.ControlSocket))
            File.Delete(_paths.ControlSocket); // stale socket from a crashed instance

        _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _listener.Bind(new UnixDomainSocketEndPoint(_paths.ControlSocket));
        _listener.Listen(8);
        _ = Task.Run(AcceptSocketsAsync);
        Log.Info(Source, $"Listening on {_paths.ControlSocket}");
        return true;
    }

    private async Task AcceptSocketsAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var client = await _listener!.AcceptAsync(_cts.Token).ConfigureAwait(false);
                _ = Task.Run(() => ServeAsync(new NetworkStream(client, ownsSocket: true)));
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Log.Warn(Source, $"Accept failed: {ex.Message}");
            }
        }
    }

    private async Task AcceptPipesAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(AppPaths.ControlPipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);
                var connected = pipe;
                pipe = null;
                _ = Task.Run(() => ServeAsync(connected));
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Log.Warn(Source, $"Pipe accept failed: {ex.Message}");
                await Task.Delay(500).ConfigureAwait(false);
            }
            finally
            {
                pipe?.Dispose();
            }
        }
    }

    private async Task ServeAsync(Stream stream)
    {
        await using var owned = stream;
        try
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
            var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
            var line = await reader.ReadLineAsync(_cts.Token).ConfigureAwait(false);
            if (line is null)
                return;
            var request = JsonSerializer.Deserialize(line, CommandJsonContext.Default.CommandRequest) ?? new CommandRequest();

            using var connection = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            // Detect the client going away while streaming.
            _ = Task.Run(async () =>
            {
                try
                {
                    var buffer = new char[1];
                    while (await reader.ReadAsync(buffer, connection.Token).ConfigureAwait(false) > 0)
                    {
                    }
                }
                catch
                {
                }
                await connection.CancelAsync().ConfigureAwait(false);
            });

            await foreach (var response in _handler(request, connection.Token).WithCancellation(connection.Token).ConfigureAwait(false))
                await writer.WriteLineAsync(JsonSerializer.Serialize(response, CommandJsonContext.Default.CommandResponse).AsMemory(), connection.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Control connection failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (_listener is null)
            return; // never owned the channel (another instance is running)
        _listener.Dispose();
        if (File.Exists(_paths.ControlSocket))
        {
            try
            {
                File.Delete(_paths.ControlSocket);
            }
            catch (IOException)
            {
            }
        }
    }
}
