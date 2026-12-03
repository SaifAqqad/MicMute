// micmute-cli: console front-end for MicMute (Windows' MicMute.exe is a GUI app and can't print to a
// terminal). Exposed as `micmute` by Scoop/winget. Forwards commands to the running instance and
// starts MicMute.exe in the background when needed.
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Ipc;

var options = CommandLineParser.Parse(args);
if (options.ShowHelp || options.Command is null)
{
    Console.WriteLine(CommandLineParser.HelpText);
    return options.ShowHelp ? 0 : 64;
}

var paths = AppPaths.Resolve(options.ConfigPath);
var app = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "MicMute.exe" : "MicMute");
return CliClient.Run(paths, options.Command, options.NoStart,
    File.Exists(app) ? () => CliClient.StartDetached(app, paths, options.ConfigPath) : null);
