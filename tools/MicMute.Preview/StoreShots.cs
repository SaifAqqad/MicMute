using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MicMute.App.Controls;
using MicMute.App.Settings;
using MicMute.App.ViewModels;
using MicMute.Core.Config;

namespace MicMute.Preview;

/// <summary>
/// The Microsoft Store listing's screenshots: the settings window as the Store build on Windows shows
/// it, on the icon's orange, as 3840x2160 PNGs named in the order the listing shows them.
/// </summary>
internal static class StoreShots
{
    private const double Scale = 2;
    private static readonly Size Canvas = new(1920, 1080);
    private static readonly Size WindowSize = new(1280, 820);

    public static void Render(string output, Func<AppConfig> sampleConfig)
    {
        var shots = new (string Name, ThemeVariant Theme, SettingsPage Page, int Tab)[]
        {
            ("1-hotkeys", ThemeVariant.Light, SettingsPage.Profile, 0),
            ("2-sound-and-display", ThemeVariant.Light, SettingsPage.Profile, 1),
            ("3-controllers", ThemeVariant.Dark, SettingsPage.Profile, 0),
            ("4-apps", ThemeVariant.Light, SettingsPage.Profile, 3),
            ("5-behavior", ThemeVariant.Dark, SettingsPage.Profile, 2),
            ("6-actions", ThemeVariant.Light, SettingsPage.Profile, 4),
            ("7-hotkeys-dark", ThemeVariant.Dark, SettingsPage.Profile, 0),
        };

        foreach (var (name, theme, page, tab) in shots)
        {
            Application.Current!.RequestedThemeVariant = theme;
            var vm = new SettingsViewModel(new PreviewHost { Store = true }, WindowsConfig(sampleConfig())) { Page = page };
            if (name == "3-controllers")
            {
                vm.SelectedProfile = vm.Profiles[1];
            }

            if (name == "6-actions")
            {
                vm.SelectedProfile.Actions[1].IsExpanded = true;
            }

            WindowChrome.DrawsOwnTitleBar = false;
            var window = new SettingsWindow { DataContext = vm, Width = WindowSize.Width, Height = WindowSize.Height };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            if (window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault() is { } tabs)
            {
                tabs.SelectedIndex = tab;
            }

            var file = Path.Combine(output, $"{name}.png");
            Compose(Capture(window), theme == ThemeVariant.Dark, file);
            Console.WriteLine(file);
            window.Close();
            vm.Dispose();
        }
    }

    /// <summary>The sample settings with a Windows script in place of the Linux one.</summary>
    private static AppConfig WindowsConfig(AppConfig config)
    {
        foreach (var action in config.Profiles.SelectMany(p => p.Actions).OfType<ShellActionConfig>())
        {
            action.Shell = "powershell";
            action.Script = "Write-Host \"Microphone $env:MICMUTE_MIC_STATE\"";
        }

        return config;
    }

    /// <summary>The window at 2x as the compositor draws it, once its animations have settled.</summary>
    private static Bitmap Capture(TopLevel window)
    {
        window.SetRenderScaling(Scale);
        for (var i = 0; i < 40; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        using var frame = window.CaptureRenderedFrame()!;
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return new Bitmap(stream);
    }

    /// <summary>The window with Windows 11's rounded corners and shadow, a little below the middle of the canvas.</summary>
    private static void Compose(Bitmap shot, bool dark, string file)
    {
        const double Radius = 8;
        var window = new Panel
        {
            Width = WindowSize.Width,
            Height = WindowSize.Height,
            Children =
            {
                new Border
                {
                    CornerRadius = new CornerRadius(Radius),
                    Background = new SolidColorBrush(Color.Parse(dark ? "#202020" : "#F3F3F3")),
                    BoxShadow = BoxShadows.Parse("0 24 64 0 #59000000, 0 4 12 0 #33000000"),
                },
                new Border
                {
                    CornerRadius = new CornerRadius(Radius),
                    ClipToBounds = true,
                    Child = new Image { Source = shot, Width = WindowSize.Width, Height = WindowSize.Height },
                },
                new Border
                {
                    CornerRadius = new CornerRadius(Radius),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.Parse(dark ? "#33FFFFFF" : "#26000000")),
                },
            },
        };
        var backdrop = new Border
        {
            Width = Canvas.Width,
            Height = Canvas.Height,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#FF9A5A"), 0), new GradientStop(Color.Parse("#F04A1D"), 1) },
            },
            Padding = new Thickness(0, (Canvas.Height - WindowSize.Height) * 0.6, 0, 0),
            Child = new Panel { Children = { window }, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top },
        };
        var root = new LayoutTransformControl { LayoutTransform = new ScaleTransform(Scale, Scale), Child = backdrop };
        var total = new Size(Canvas.Width * Scale, Canvas.Height * Scale);
        root.Measure(total);
        root.Arrange(new Rect(total));
        using var image = new RenderTargetBitmap(new PixelSize((int)total.Width, (int)total.Height));
        image.Render(root);
        image.Save(file, PngBitmapEncoderOptions.Default);
    }
}