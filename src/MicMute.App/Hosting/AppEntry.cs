using Avalonia;
using Avalonia.Controls;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Ipc;
using MicMute.Platform.MacOS.Shell;
using MicMute.Platform.Windows.Shell;
using System.Reflection;
using System.Runtime.Versioning;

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

        var paths = AppPaths.Resolve(options.ConfigPath, OperatingSystem.IsWindows() ? WindowsPackage.DataDirectory : null);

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

        if (OperatingSystem.IsWindows())
        {
            CopySetupConfigIntoPackage(paths);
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

    /// <summary>The Store build's first start takes over a setup install's settings (a copy; see <see cref="StoreConfigSeed"/>).</summary>
    [SupportedOSPlatform("windows")]
    private static void CopySetupConfigIntoPackage(AppPaths paths)
    {
        if (!WindowsPackage.IsPackaged)
        {
            return;
        }

        try
        {
            if (StoreConfigSeed.CopyIfMissing(AppPaths.WindowsConfigDirectory, paths))
            {
                Log.Info("Main", $"Copied the settings from {AppPaths.WindowsConfigDirectory}");
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Main", $"Couldn't copy the settings from {AppPaths.WindowsConfigDirectory}: {ex.Message}");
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