using Avalonia;
using Avalonia.Media;
using MicMute.App.Hosting;
using MicMute.Platform.MacOS.Input;
using MicMute.Platform.Windows.Shell;
using System.Runtime.Versioning;
using Velopack;

namespace MicMute.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (OperatingSystem.IsMacOS() && args is [MacPermissions.HelperOption, var request])
        {
            return MacPermissions.RunAsHelper(request);
        }

        // Must run before the app: handles Velopack's install, update and uninstall hooks, then returns.
        // The Store build is installed and updated by the Store instead.
        if (!(OperatingSystem.IsWindows() && WindowsPackage.IsPackaged))
        {
            var velopack = VelopackApp.Build();
            if (OperatingSystem.IsWindows())
            {
                AddWindowsHooks(velopack);
            }

            velopack.Run();
        }

        return AppEntry.Run(args);
    }

    /// <summary>Used by the Avalonia designer and the preview tool.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
#pragma warning disable AVALONIA_X11_CSD // Lets the settings window draw its own title bar on GNOME; other windows are unaffected.
        .With(new X11PlatformOptions { EnableDrawnDecorations = true })
#pragma warning restore AVALONIA_X11_CSD
        .With(new FontManagerOptions
        {
            DefaultFamilyName = DefaultFontFamily,
        })
        .With(new MacOSPlatformOptions { ShowInDock = false }) // MicMute lives in the menu bar
        .LogToTrace();

    /// <summary>
    /// Segoe UI on Windows and the system font on macOS. Linux desktops' default fonts vary a lot
    /// (and often lack the weights the UI uses), so it uses the bundled Inter there.
    /// </summary>
    public static string? DefaultFontFamily =>
        OperatingSystem.IsWindows() ? "Segoe UI Variable Text, Segoe UI"
        : OperatingSystem.IsMacOS() ? null
        : "fonts:Inter#Inter";

    /// <summary>Uninstalling shouldn't leave a startup entry pointing at a deleted MicMute.</summary>
    [SupportedOSPlatform("windows")]
    private static void AddWindowsHooks(VelopackApp velopack) =>
        velopack.OnBeforeUninstallFastCallback(_ => new WindowsAutostart().SetEnabled(false, elevated: false, ""));
}