namespace MicMute.Core.Commands;

/// <summary>Options that start the app (as opposed to commands sent to a running instance).</summary>
public sealed class LaunchOptions
{
    public string? Profile { get; set; }

    public bool Debug { get; set; }

    public string? LogFile { get; set; }

    public string? ConfigPath { get; set; }

    public bool Background { get; set; }

    /// <summary>A command to run against the (possibly newly started) instance.</summary>
    public CommandRequest? Command { get; set; }

    public bool NoStart { get; set; }

    public bool ShowHelp { get; set; }

    public bool ShowVersion { get; set; }

    public List<string> Ignored { get; } = [];
}

/// <summary>
/// Parses both MicMute 1.x style (<c>/profile=X /noUI /debug /logFile=F</c>) and the new style
/// (<c>--profile X</c>, <c>micmute toggle --mic 1</c>).
/// </summary>
public static class CommandLineParser
{
    private static readonly HashSet<string> s_commands = new(StringComparer.OrdinalIgnoreCase)
    {
        "toggle", "mute", "unmute", "ptt", "profile", "devices", "status", "overlay", "osd",
        "hotkeys", "settings", "config", "logs", "reload", "quit", "exit",
    };

    /// <summary>Options that take a value (all others are flags).</summary>
    private static readonly HashSet<string> s_valueOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "profile", "log-file", "logfile", "config", "mic", "mode", "timeout", "page", "state",
    };

    public static bool IsCommand(string word) => s_commands.Contains(word);

    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        var options = new LaunchOptions();
        CommandRequest? command = null;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];

            // v1 style: /name=value or /flag (also -name=value).
            if (command is null && arg.Length > 1 && arg[0] == '/' && !arg[1..].Contains('/') && !File.Exists(arg))
            {
                var (name, value) = SplitAssignment(arg[1..]);
                ApplyLaunchOption(options, name, value, isV1: true);
                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal) || (arg.Length == 2 && arg[0] == '-'))
            {
                var (name, value) = SplitAssignment(arg.TrimStart('-'));
                if (value is null && s_valueOptions.Contains(name) && i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    value = args[++i];

                if (command is not null)
                {
                    if (!command.Options.TryGetValue(name, out var list))
                        command.Options[name] = list = [];
                    if (value is not null)
                        list.Add(value);
                    if (name.Equals("no-start", StringComparison.OrdinalIgnoreCase))
                        options.NoStart = true;
                    continue;
                }

                ApplyLaunchOption(options, name, value, isV1: false);
                continue;
            }

            if (command is null && IsCommand(arg))
            {
                command = new CommandRequest { Words = [arg.ToLowerInvariant()] };
                continue;
            }

            if (command is not null)
            {
                command.Words.Add(arg);
                continue;
            }

            options.Ignored.Add(arg);
        }

        options.Command = command;
        return options;
    }

    private static void ApplyLaunchOption(LaunchOptions options, string name, string? value, bool isV1)
    {
        switch (name.ToLowerInvariant())
        {
            case "profile":
                options.Profile = value;
                break;
            case "debug":
                options.Debug = value is null || IsTruthy(value);
                break;
            case "logfile":
            case "log-file":
                options.LogFile = value;
                break;
            case "config":
                options.ConfigPath = value;
                break;
            case "background":
            case "minimized":
                options.Background = true;
                break;
            case "no-start":
                options.NoStart = true;
                break;
            case "help":
            case "h":
            case "?":
                options.ShowHelp = true;
                break;
            case "version":
            case "v":
                options.ShowVersion = true;
                break;
            case "noui":
            case "reload":
            case "updater":
            case "installpath":
                // v1 options that MicMute 2 doesn't need; accepted so old shortcuts/tasks keep working.
                options.Ignored.Add((isV1 ? "/" : "--") + name);
                break;
            default:
                options.Ignored.Add((isV1 ? "/" : "--") + name);
                break;
        }
    }

    private static (string Name, string? Value) SplitAssignment(string text)
    {
        var eq = text.IndexOf('=');
        return eq < 0 ? (text, null) : (text[..eq], text[(eq + 1)..]);
    }

    private static bool IsTruthy(string value) => value is "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);

    public const string HelpText = """
        MicMute — microphone mute control

        Usage:
          micmute [launch options]
          micmute <command> [options]

        Launch options:
          --profile <name>     Start with this profile (v1: /profile=<name>)
          --debug              Debug menu and verbose log (v1: /debug)
          --log-file <path>    Also write the log to a file (v1: /logFile=<path>)
          --config <path>      Use a specific config file
          --background         Start without opening any window

        Commands (sent to the running instance; started in the background if needed):
          toggle | mute | unmute       [--mic <selector>]... [--quiet]
          ptt press | release          [--mic <selector>] [--mode ptt|ptm] [--no-delay] [--timeout <ms>]
          ptt hybrid press | release   [--mic <selector>]
          profile <name> | next | previous | default | list [--json]
          devices [--json]             List capture devices
          status [--json] [--watch]    Exit code: 0 unmuted, 1 muted, 2 unavailable, 3 not running
          overlay show | hide | toggle | lock | unlock
          osd "<text>" [--state muted|unmuted|info]
          hotkeys pause | resume | toggle
          settings [--page hotkeys|feedback|automation|actions|global|permissions|about]
          config path | open
          logs [--follow]
          reload | quit

        Microphone selectors: default, all, 1, 2, …, an exact device name, a device ID,
        vm:strip:0 / vm:bus:1 (Voicemeeter), name~<text>.

        Other options: --no-start (don't start MicMute for a command), --help, --version
        """;
}
