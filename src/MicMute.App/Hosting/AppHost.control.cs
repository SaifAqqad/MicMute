using MicMute.Core.Commands;
using MicMute.Core.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;

namespace MicMute.App.Hosting;

/// <summary>Commands from the control channel (CLI): one response, or a stream for watch/follow.</summary>
internal sealed partial class AppHost
{
    private IAsyncEnumerable<CommandResponse> HandleCommandAsync(CommandRequest request, CancellationToken ct)
    {
        if (request.Verb == "status" && request.Has("watch"))
        {
            return WatchStatusAsync(request.Has("json"), ct);
        }

        if (request.Verb == "logs" && request.Has("follow"))
        {
            return FollowLogsAsync(ct);
        }

        return Single(_dispatcher.Invoke(() => _service.Execute(request)));
    }

    private static async IAsyncEnumerable<CommandResponse> Single(CommandResponse response)
    {
        await Task.CompletedTask;
        yield return response;
    }

    /// <summary>One line per state change until the client disconnects (`micmute status --watch`).</summary>
    private async IAsyncEnumerable<CommandResponse> WatchStatusAsync(bool json, [EnumeratorCancellation] CancellationToken ct)
    {
        var last = string.Empty;
        while (!ct.IsCancellationRequested)
        {
            // Waits for the change after this reading, taken together on the core thread: a change
            // in between (a quick push-to-talk tap) would otherwise leave the watcher on the old state.
            var next = new TaskCompletionSource<StatusSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
            var status = _dispatcher.Invoke(() =>
            {
                _statusWaiters.Add(next);
                return _service.GetStatus();
            });
            var line = json ? JsonSerializer.Serialize(status, CommandJsonContext.Default.StatusSnapshot) : status.State;
            if (line != last)
            {
                last = line;
                yield return new CommandResponse { Output = line, ExitCode = ExitCodeFor(status.State) };
            }

            try
            {
                await next.Task.WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }
        }
    }

    private static int ExitCodeFor(string state) => state switch
    {
        "unmuted" => 0,
        "muted" => 1,
        _ => 2,
    };

    /// <summary>The recent log, then new entries as they're written (`micmute logs --follow`).</summary>
    private static async IAsyncEnumerable<CommandResponse> FollowLogsAsync([EnumeratorCancellation] CancellationToken ct)
    {
        var queue = Channel.CreateUnbounded<string>();
        void Sink(LogEntry entry) => queue.Writer.TryWrite(entry.ToString());

        foreach (var entry in Log.Entries.TakeLast(50))
        {
            yield return CommandResponse.Ok(entry.ToString());
        }

        Log.EntryAdded += Sink;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                string line;
                try
                {
                    line = await queue.Reader.ReadAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    yield break;
                }

                yield return CommandResponse.Ok(line);
            }
        }
        finally
        {
            Log.EntryAdded -= Sink;
        }
    }
}