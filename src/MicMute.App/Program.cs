using Avalonia;
using Avalonia.Media;
using MicMute.App.Services;
using MicMute.Platform.Windows.Shell;
using System.Runtime.Versioning;
using Velopack;

namespace MicMute.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Must run first: handles Velopack's install, update and uninstall hooks, then returns.
        var velopack = VelopackApp.Build();
        if (OperatingSystem.IsWindows())
        {
            AddWindowsHooks(velopack);
        }

        velopack.Run();
        return AppEntry.Run(args);
    }

    /// <summary>Used by the Avalonia designer and the preview tool.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .With(new FontManagerOptions
        {
            DefaultFamilyName = OperatingSystem.IsWindows() ? "Segoe UI Variable Text, Segoe UI" : null,
        })
        .LogToTrace();

    /// <summary>Uninstalling shouldn't leave a startup entry pointing at a deleted MicMute.</summary>
    [SupportedOSPlatform("windows")]
    private static void AddWindowsHooks(VelopackApp velopack) =>
        velopack.OnBeforeUninstallFastCallback(_ => new WindowsAutostart().SetEnabled(false, elevated: false, ""));
}