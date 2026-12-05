using MicMute.Core.Diagnostics;
using System.Diagnostics;

namespace MicMute.Core.Platform.Shell;

/// <summary>Starts processes hidden (no console window), with a timeout and output captured to the log.</summary>
public sealed class DefaultProcessLauncher : IProcessLauncher
{
    private const string Source = "Process";

    public async Task<int?> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string? rawArguments,
        IReadOnlyDictionary<string, string> environment,
        string? standardInput,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = standardInput is not null,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };
        if (rawArguments is not null)
        {
            info.Arguments = rawArguments;
        }
        else
        {
            foreach (var argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }
        }
        foreach (var (key, value) in environment)
        {
            info.Environment[key] = value;
        }

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new InvalidOperationException("Process.Start returned null");
        }
        catch (Exception ex)
        {
            Log.Error(Source, $"Can't start '{fileName}'", ex);
            return null;
        }

        using (process)
        {
            if (standardInput is not null)
            {
                await process.StandardInput.WriteAsync(standardInput.AsMemory(), cancellationToken).ConfigureAwait(false);
                process.StandardInput.Close();
            }

            var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Log.Warn(Source, $"'{Path.GetFileName(fileName)}' timed out after {timeout.TotalSeconds:0}s; killing it");
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                }
                return null;
            }

            var output = (await stdout.ConfigureAwait(false)).Trim();
            var error = (await stderr.ConfigureAwait(false)).Trim();
            if (output.Length > 0)
            {
                Log.Debug(Source, $"{Path.GetFileName(fileName)}: {Truncate(output)}");
            }

            if (error.Length > 0)
            {
                Log.Warn(Source, $"{Path.GetFileName(fileName)} (stderr): {Truncate(error)}");
            }

            return process.ExitCode;
        }
    }

    private static string Truncate(string text) => text.Length > 500 ? text[..500] + "…" : text;
}