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
        var (file, args) = DetachedCommand(executable, configOverride, OperatingSystem.IsMacOS());
        Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false })?.Dispose();
    }

    /// <summary>
    /// On macOS an app goes through "open": started directly, it would count as part of the terminal,
    /// and macOS would ask for (and check) the terminal's permissions instead of MicMute's.
    /// </summary>
    public static (string File, IReadOnlyList<string> Args) DetachedCommand(string executable, string? configOverride, bool isMacOS)
    {
        string[] args = configOverride is null ? ["--background"] : ["--background", "--config", configOverride];
        var bundleEnd = executable.LastIndexOf(".app/Contents/MacOS/", StringComparison.Ordinal);
        return isMacOS && bundleEnd > 0
            ? ("/usr/bin/open", ["-g", "-a", executable[..(bundleEnd + ".app".Length)], "--args", .. args])
            : (executable, args);
    }
}