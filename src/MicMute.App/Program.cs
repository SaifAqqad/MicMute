using Avalonia;
using Avalonia.Media;
using MicMute.App.Services;

namespace MicMute.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) => AppEntry.Run(args);

    /// <summary>Used by the Avalonia designer and the preview tool.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .With(new FontManagerOptions
        {
            DefaultFamilyName = OperatingSystem.IsWindows() ? "Segoe UI Variable Text, Segoe UI" : null,
        })
        .LogToTrace();
}
