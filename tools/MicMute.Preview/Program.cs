// Renders MicMute's windows headlessly to PNG files for design review:
//   dotnet run --project tools/MicMute.Preview -- <output-dir> [--lang <code>]
// --lang renders in another interface language (e.g. "ar" to check the right-to-left layout).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MicMute.App;
using MicMute.App.ViewModels;
using MicMute.App.Views;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Preview;

var language = args.SkipWhile(a => a != "--lang").Skip(1).FirstOrDefault();
var output = args.Where((a, i) => a != "--lang" && (i == 0 || args[i - 1] != "--lang")).FirstOrDefault() ?? "preview";
Directory.CreateDirectory(output);
InterfaceLanguage.Set(language);

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHarfBuzz()
    .WithInterFont()
    .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" }) // the app's Linux font
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();

var config = SampleConfig();
foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
{
    Application.Current!.RequestedThemeVariant = theme;
    var pages = new[]
    {
        ("hotkeys", SettingsPage.Profile, 0), ("sound", SettingsPage.Profile, 1), ("behavior", SettingsPage.Profile, 2),
        ("apps", SettingsPage.Profile, 3), ("actions", SettingsPage.Profile, 4), ("actions-full", SettingsPage.Profile, 4), ("sounds-dialog", SettingsPage.Profile, 1), ("sound-full", SettingsPage.Profile, 1), ("icons-dialog", SettingsPage.Profile, 1),
        ("general", SettingsPage.General, 0), ("permissions", SettingsPage.Permissions, 0), ("about", SettingsPage.About, 0),
    };
    foreach (var (name, page, tab) in pages)
    {
        var vm = new SettingsViewModel(new PreviewHost(), config) { Page = page };
        if (name == "sounds-dialog")
        {
            vm.SelectedProfile.OpenSoundsCommand.Execute(null);
        }

        if (name == "icons-dialog")
        {
            vm.SelectedProfile.OpenIconsCommand.Execute(null);
        }

        if (name == "actions")
        {
            vm.SelectedProfile.Actions[0].IsExpanded = true;
        }

        if (page == SettingsPage.About)
        {
            vm.CheckUpdatesCommand.Execute(null);
        }

        // "-full" pages are tall enough to show the whole tab.
        SettingsWindow.DrawsOwnTitleBar = false;
        var window = new SettingsWindow { DataContext = vm, Width = 1080, Height = name.EndsWith("-full", StringComparison.Ordinal) ? 1400 : 760 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault() is { } tabs)
        {
            tabs.SelectedIndex = tab;
        }

        Dispatcher.UIThread.RunJobs();

        // Let transitions and entrance animations finish so the capture shows the resting state.
        for (var i = 0; i < 40; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        var frame = window.CaptureRenderedFrame();
        var file = Path.Combine(output, $"{theme}-{name}.png".ToLowerInvariant());
        frame?.Save(file, PngBitmapEncoderOptions.Default);
        Console.WriteLine(file);
        window.Close();
    }
}

static AppConfig SampleConfig()
{
    var config = AppConfig.CreateDefault();
    var p = config.Profiles[0];
    p.Microphones[0] = new MicrophoneConfig
    {
        Device = DeviceSelector.Named("Headset Microphone (Razer Barracuda X)"),
        Mode = HotkeyMode.PushToTalk,
        Hybrid = true,
        MuteHotkey = AhkHotkeyParser.Parse("~*RShift"),
    };
    p.Sound.Enabled = true;
    p.Osd.Enabled = true;
    p.Overlay.Enabled = true;
    p.AfkTimeoutMs = 90_000;
    p.LinkedApps = [new AppMatcher("discord")];
    p.AutoExitApps = [new AppMatcher("VALORANT-Win64-Shipping.exe")];
    p.Actions = [new ShellActionConfig { Shell = "bash", Script = "notify-send \"Mic $MICMUTE_MIC_STATE\"" }, new OpenRgbActionConfig()];
    var gaming = ProfileConfig.CreateDefault("Gaming");
    gaming.Microphones[0].MuteHotkey = AhkHotkeyParser.Parse("<^>!m");
    config.Profiles.Add(gaming);
    config.Profiles.Add(ProfileConfig.CreateDefault("Meetings"));
    return config;
}