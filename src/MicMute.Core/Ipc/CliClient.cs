using MicMute.Core.Commands;
using MicMute.Core.Config;
using System.Diagnostics;

namespace MicMute.Core.Ipc;

/// <summary>Sends a command to the running MicMute (starting it in the background if needed) and prints the result.</summary>
public static class CliClient
{
    public const int NotRunning = 3;

    /// <param name="startInstance">Starts MicMute in the background; null when it can't be started from here.</param>
    public static int Run(AppPaths paths, CommandRequest request, bool noStart, Action? startInstance)
    {
        if (!ControlChannel.TryConnect(paths, TimeSpan.FromMilliseconds(500), out var stream))
        {
            if (noStart || startInstance is null)
            {
                if (request.Verb == "status" && !request.Has("json"))
                {
                    Console.Error.WriteLine("MicMute isn't running.");
                }

                return NotRunning;
            }

            startInstance();
            var sw = Stopwatch.StartNew();
            while (!ControlChannel.TryConnect(paths, TimeSpan.FromMilliseconds(300), out stream))
            {
                if (sw.Elapsed > TimeSpan.FromSeconds(15))
                {
                    Console.Error.WriteLine("MicMute didn't start in time.");
                    return NotRunning;
                }
                Thread.Sleep(200);
            }
        }

        using var _ = stream!;
        var exit = 0;
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };
        try
        {
            var task = Task.Run(async () =>
            {
                await foreach (var response in ControlChannel.SendAsync(stream!, request, cts.Token))
                {
                    if (!string.IsNullOrEmpty(response.Output))
                    {
                        Console.Out.WriteLine(response.Output);
                    }

                    if (!string.IsNullOrEmpty(response.Error))
                    {
                        Console.Error.WriteLine(response.Error);
                    }

                    exit = response.ExitCode;
                }
            });
            task.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        return exit;
    }

    /// <summary>Starts the given executable detached with --background (and the same config).</summary>
    public static void StartDetached(string executable, AppPaths paths, string? configOverride)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false };
        info.ArgumentList.Add("--background");
        if (configOverride is not null)
        {
            info.ArgumentList.Add("--config");
            info.ArgumentList.Add(configOverride);
        }
        Process.Start(info)?.Dispose();
    }
}