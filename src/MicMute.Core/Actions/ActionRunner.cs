using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Shell;
using System.Text;

namespace MicMute.Core.Actions;

/// <summary>
/// Runs a profile's actions on every state change. Each action has its own ordered queue, so a quick
/// mute → unmute is executed in order, and nothing ever blocks the hotkey path.
/// </summary>
public sealed class ActionRunner : IDisposable
{
    private const string Source = "Actions";
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    private readonly IProcessLauncher _processes;
    private readonly Func<string, ILightingService?> _lighting;
    private readonly CancellationTokenSource _cts = new();
    private readonly Dictionary<ActionConfig, Task> _queues = [];
    private readonly Lock _lock = new();

    public ActionRunner(IProcessLauncher processes, Func<string, ILightingService?> lighting)
    {
        _processes = processes;
        _lighting = lighting;
    }

    public void Run(IEnumerable<ActionConfig> actions, ActionContext context)
    {
        // Every OpenRGB color of the profile goes over in one set: the service keeps reapplying that
        // set when devices come back, and a later set replaces it, so an action that's gone stops.
        var openRgb = new List<LightingRequest>();
        foreach (var action in actions)
        {
            if (!action.Enabled)
            {
                continue;
            }

            switch (action)
            {
                case OpenRgbActionConfig rgb:
                    openRgb.Add(rgb.ToRequest(context.IsMuted));
                    continue;
                case AuraSyncActionConfig aura:
                    RunAura(aura, context, openRgb);
                    continue;
            }

            lock (_lock)
            {
                var previous = _queues.GetValueOrDefault(action, Task.CompletedTask);
                _queues[action] = previous.ContinueWith(_ => RunProcessAsync(action, context), _cts.Token, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
            }
        }

        // Lighting is latest-wins inside the service, so it doesn't need a queue.
        if (_lighting("OpenRGB") is { IsPaused: false } service)
        {
            service.SetColors(openRgb);
        }
    }

    private void RunAura(AuraSyncActionConfig aura, ActionContext context, List<LightingRequest> openRgb)
    {
        var color = context.IsMuted ? aura.MuteColor : aura.UnmuteColor;

        // Aura SDK on Windows; OpenRGB elsewhere or when Armoury Crate isn't installed.
        if (_lighting("AuraSync") is { IsAvailable: true } service)
        {
            if (!service.IsPaused)
            {
                service.SetColors([new LightingRequest(color)]);
            }
        }
        else if (_lighting("OpenRGB") is null)
        {
            Log.Debug(Source, "Aura Sync action skipped: neither the Aura SDK nor OpenRGB is available");
        }
        else
        {
            openRgb.Add(new LightingRequest(color));
        }
    }

    private async Task RunProcessAsync(ActionConfig action, ActionContext context)
    {
        try
        {
            var command = BuildCommand(action, context);
            if (command is null)
            {
                return;
            }

            var (file, args, raw, stdin) = command.Value;
            Log.Debug(Source, $"Running {action.Type} action: {Path.GetFileName(file)}");
            var exit = await _processes.RunAsync(file, args, raw, context.Environment, stdin, DefaultTimeout, _cts.Token).ConfigureAwait(false);
            if (exit is not null and not 0)
            {
                Log.Warn(Source, $"{action.Type} action exited with code {exit}");
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Log.Error(Source, $"Error running '{action.Type}' action", ex);
        }
    }

    /// <summary>Builds the process to start for an action (public for tests and the editor's "Test" button).</summary>
    public static (string File, IReadOnlyList<string> Args, string? RawArgs, string? StdIn)? BuildCommand(ActionConfig action, ActionContext context)
    {
        switch (action)
        {
            case ProgramActionConfig program when !string.IsNullOrWhiteSpace(program.Program):
                var argsText = context.Substitute(program.Args ?? string.Empty);
                if (OperatingSystem.IsWindows())
                {
                    return (program.Program, [], argsText, null); // CreateProcess command line, exactly like v1's Run
                }

                if (OperatingSystem.IsMacOS() && program.Program.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                {
                    return ("/usr/bin/open", ["-a", program.Program, "--args", .. CommandLine.Split(argsText)], null, null);
                }

                return (program.Program, CommandLine.Split(argsText), null, null);

            // Only in a config that skipped ProfileConfig.Normalize.
            case PowershellActionConfig ps:
                return BuildCommand(ps.ToShellAction(), context);

            case ShellActionConfig shell when !string.IsNullOrWhiteSpace(shell.Script):
                var body = context.Substitute(shell.Script);
                var name = shell.EffectiveShell;
                var shellName = Path.GetFileNameWithoutExtension(name);
                if (shellName.Equals("powershell", StringComparison.OrdinalIgnoreCase) || shellName.Equals("pwsh", StringComparison.OrdinalIgnoreCase))
                {
                    // Encoded like v1, so any script text survives the command line.
                    var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("& {\r\n" + body + "\r\n}"));
                    var exe = ResolvePowershell(shellName, name);
                    return (exe, ["-NoProfile", "-NonInteractive", .. OperatingSystem.IsWindows() ? (string[])["-WindowStyle", "Hidden"] : [], "-EncodedCommand", encoded], null, null);
                }

                if (shellName.Equals("cmd", StringComparison.OrdinalIgnoreCase))
                {
                    return ("cmd.exe", [], "/d /q /c " + body.ReplaceLineEndings(" & "), null);
                }
                // Pass the script on stdin so quoting never matters.
                return (name, [], null, body);

            default:
                return null;
        }
    }

    /// <summary>
    /// "powershell" is Windows PowerShell 5.1 from System32 (so a PATH entry can't stand in for it), and
    /// pwsh elsewhere, which has no powershell command. A path is used as given.
    /// </summary>
    private static string ResolvePowershell(string program, string name)
    {
        if (name.IndexOfAny(['/', '\\']) >= 0)
        {
            return name;
        }

        if (program.Equals("pwsh", StringComparison.OrdinalIgnoreCase))
        {
            return "pwsh";
        }

        return OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe")
            : "pwsh";
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}