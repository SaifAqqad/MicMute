// Renders MicMute's windows headlessly to PNG files for design review:
//   dotnet run --project tools/MicMute.Preview -- <output-dir>
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MicMute.App;
using MicMute.App.ViewModels;
using MicMute.App.Views;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Preview;

var output = args.FirstOrDefault() ?? "preview";
Directory.CreateDirectory(output);

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHarfBuzz()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();

var config = SampleConfig();
foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
{
    Application.Current!.RequestedThemeVariant = theme;
    foreach (var (name, page, tab) in new[] { ("hotkeys", SettingsPage.Profile, 0), ("feedback", SettingsPage.Profile, 1), ("automation", SettingsPage.Profile, 2), ("actions", SettingsPage.Profile, 3), ("general", SettingsPage.General, 0), ("permissions", SettingsPage.Permissions, 0), ("about", SettingsPage.About, 0) })
    {
        var vm = new SettingsViewModel(new PreviewHost(), config) { Page = page };
        if (page == SettingsPage.About)
        {
            vm.CheckUpdatesCommand.Execute(null);
        }

        var window = new SettingsWindow { DataContext = vm, Width = 1080, Height = 740 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault() is { } tabs)
        {
            tabs.SelectedIndex = tab;
        }

        Dispatcher.UIThread.RunJobs();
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
    p.LinkedApps = [new AppMatcher("discord")];
    p.AutoExitApps = [new AppMatcher("VALORANT-Win64-Shipping.exe")];
    p.Actions = [new ShellActionConfig { Shell = "bash", Script = "notify-send \"Mic $MICMUTE_MIC_STATE\"" }, new OpenRgbActionConfig()];
    var gaming = ProfileConfig.CreateDefault("Gaming");
    gaming.Microphones[0].MuteHotkey = AhkHotkeyParser.Parse("<^>!m");
    config.Profiles.Add(gaming);
    config.Profiles.Add(ProfileConfig.CreateDefault("Meetings"));
    return config;
}