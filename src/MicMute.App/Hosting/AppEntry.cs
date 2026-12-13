using Avalonia;
using Avalonia.Controls;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Ipc;
using MicMute.Platform.MacOS.Shell;
using System.Reflection;

namespace MicMute.App.Hosting;

/// <summary>Entry point: CLI client mode, forwarding to a running instance, or starting the app.</summary>
internal static class AppEntry
{
    public static string Version =>
        typeof(AppEntry).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "2.0.0";

    public static int Run(string[] args)
    {
        var options = CommandLineParser.Parse(args);
        if (options.ShowHelp)
        {
            Console.WriteLine(CommandLineParser.HelpText);
            return 0;
        }
        if (options.ShowVersion)
        {
            Console.WriteLine($"MicMute {Version}");
            return 0;
        }

        if (options.Command is null && options.UnknownCommand is { } unknown)
        {
            Console.Error.WriteLine($"Unknown command '{unknown}'. Run 'micmute --help'.");
            return 64;
        }

        var paths = AppPaths.Resolve(options.ConfigPath);

        if (options.Command is { } command)
        {
            return CliClient.Run(paths, command, options.NoStart, Environment.ProcessPath is { } exe
                ? () => CliClient.StartDetached(exe, paths, options.ConfigPath)
                : null);
        }

        // Single instance: a second launch opens the running instance's settings (v1 replaced it).
        if (ControlChannel.TryConnect(paths, TimeSpan.FromMilliseconds(300), out var existing))
        {
            existing!.Dispose();
            if (!options.Background)
            {
                CliClient.Run(paths, new CommandRequest { Words = ["settings"] }, noStart: true, null);
            }

            return 0;
        }

        SetUpLogging(paths, options);
        Log.Info("Main", $"MicMute {Version} on {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        foreach (var ignored in options.Ignored)
        {
            Log.Info("Main", $"Ignoring launch option {ignored}");
        }

        if (OperatingSystem.IsMacOS())
        {
            MacDisplays.WaitUntilActive();
        }

        App.Startup = app => AppHost.StartAsync(app, options, paths);
        try
        {
            return Program.BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
        }
        catch (Exception ex)
        {
            Log.Error("Main", "Fatal error", ex);
            throw;
        }
    }

    private static void SetUpLogging(AppPaths paths, LaunchOptions options)
    {
        Log.MinimumLevel = options.Debug ? LogLevel.Debug : LogLevel.Info;
        Log.AddFileSink(Path.Combine(paths.LogDirectory, "micmute.log"));
        if (!string.IsNullOrWhiteSpace(options.LogFile))
        {
            Log.AddFileSink(options.LogFile, rotate: false);
        }

        if (options.Debug)
        {
            Log.AddConsoleSink();
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("Main", "Unhandled exception", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("Main", "Unobserved task exception", e.Exception);
            e.SetObserved();
        };
    }
}