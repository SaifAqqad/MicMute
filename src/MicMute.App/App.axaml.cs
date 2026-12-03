using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using MicMute.Core.Config;

namespace MicMute.App;

public partial class App : Application
{
    /// <summary>Set by Program before the framework starts; null in design/preview mode.</summary>
    public static Func<App, Task>? Startup { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (Startup is { } startup && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
        {
            _ = startup(this);
        }
    }

    public void ApplyTheme(ThemePreference theme) => RequestedThemeVariant = theme switch
    {
        ThemePreference.Light => ThemeVariant.Light,
        ThemePreference.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}