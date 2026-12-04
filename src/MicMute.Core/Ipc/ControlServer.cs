using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MicMute.Core.Ipc;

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
        {
            File.SetUnixFileMode(_paths.RuntimeDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        if (File.Exists(_paths.ControlSocket))
        {
            File.Delete(_paths.ControlSocket); // stale socket from a crashed instance
        }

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
            {
                return;
            }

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

                // This can run after ServeAsync returned and disposed the token source (an
                // unobserved exception otherwise); then there's nothing left to cancel.
                try
                {
                    await connection.CancelAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                }
            });

            await foreach (var response in _handler(request, connection.Token).WithCancellation(connection.Token).ConfigureAwait(false))
            {
                await writer.WriteLineAsync(JsonSerializer.Serialize(response, CommandJsonContext.Default.CommandResponse).AsMemory(), connection.Token).ConfigureAwait(false);
            }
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
        {
            return; // never owned the channel (another instance is running)
        }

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