// micmute-cli: console front-end for MicMute (Windows' MicMute.exe is a GUI app and can't print to a
// terminal). Exposed as `micmute` by Scoop/winget. Forwards commands to the running instance and
// starts MicMute.exe in the background when needed.
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Ipc;
using System.Reflection;

var options = CommandLineParser.Parse(args);
if (options.ShowVersion)
{
    var version = typeof(CommandLineParser).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];
    Console.WriteLine($"MicMute {version}");
    return 0;
}

if (options.ShowHelp || options.Command is null)
{
    Console.WriteLine(CommandLineParser.HelpText);
    return options.ShowHelp ? 0 : 64;
}

var paths = AppPaths.Resolve(options.ConfigPath);
var app = Path.Combine(InstallDirectory(), OperatingSystem.IsWindows() ? "MicMute.exe" : "MicMute");
return CliClient.Run(paths, options.Command, options.NoStart,
    File.Exists(app) ? () => CliClient.StartDetached(app, paths, options.ConfigPath) : null);

// winget runs portable apps through a symlink in its Links folder. Looking for MicMute.exe next to
// that link finds the link itself (micmute.exe; Windows names ignore case), so follow it first.
static string InstallDirectory()
{
    if (Environment.ProcessPath is { } self)
    {
        try
        {
            var target = File.ResolveLinkTarget(self, returnFinalTarget: true)?.FullName ?? self;
            return Path.GetDirectoryName(target) ?? AppContext.BaseDirectory;
        }
        catch (IOException)
        {
        }
    }

    return AppContext.BaseDirectory;
}