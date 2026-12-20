// Renders MicMute's windows headlessly to PNG files for design review:
//   dotnet run --project tools/MicMute.Preview -- <output-dir> [--lang <code>]
// --lang renders in another interface language (e.g. "ar" to check the right-to-left layout).
// --docs renders the website docs' screenshots (see DocShots) into the given folder.
// --readme renders only the README screenshots (docs/images/settings-*.png): the Hotkeys page at 2x,
// as a rounded window with a soft shadow on a transparent background.
// --store renders the Microsoft Store listing's screenshots (see StoreShots) into the given folder.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MicMute.App;
using MicMute.App.Controls;
using MicMute.App.Settings;
using MicMute.App.Setup;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Preview;

var language = args.SkipWhile(a => a != "--lang").Skip(1).FirstOrDefault();
var readme = args.Contains("--readme");
var docs = args.Contains("--docs");
var store = args.Contains("--store");
var output = args.Where((a, i) => a is not ("--lang" or "--readme" or "--docs" or "--store") && (i == 0 || args[i - 1] != "--lang")).FirstOrDefault() ?? "preview";
Directory.CreateDirectory(output);
InterfaceLanguage.Set(language);

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHarfBuzz()
    .WithInterFont()
    .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" }) // the app's Linux font
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();

if (store)
{
    StoreShots.Render(output, SampleConfig);
    return;
}

if (docs)
{
    DocShots.Render(output, SampleConfig, SetupConfig);
    return;
}

var config = SampleConfig();
foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
{
    Application.Current!.RequestedThemeVariant = theme;
    var pages = new[]
    {
        ("hotkeys", SettingsPage.Profile, 0), ("sound", SettingsPage.Profile, 1), ("behavior", SettingsPage.Profile, 2),
        ("apps", SettingsPage.Profile, 3), ("actions", SettingsPage.Profile, 4), ("actions-full", SettingsPage.Profile, 4), ("sounds-dialog", SettingsPage.Profile, 1), ("sound-full", SettingsPage.Profile, 1), ("icons-dialog", SettingsPage.Profile, 1),
        ("controller-hotkey", SettingsPage.Profile, 0), ("controllers", SettingsPage.Controllers, 0), ("controllers-empty", SettingsPage.Controllers, 0),
        ("general", SettingsPage.General, 0), ("permissions", SettingsPage.Permissions, 0), ("about", SettingsPage.About, 0),
    };
    foreach (var (name, page, tab) in readme ? pages[..1] : pages)
    {
        var vm = new SettingsViewModel(new PreviewHost { NoGamepads = name == "controllers-empty" }, config) { Page = page };
        if (name == "sounds-dialog")
        {
            vm.SelectedProfile.OpenSoundsCommand.Execute(null);
        }

        if (name == "controller-hotkey")
        {
            vm.SelectedProfile = vm.Profiles[1];
        }

        if (name == "icons-dialog")
        {
            vm.SelectedProfile.OpenIconsCommand.Execute(null);
        }

        // The short page shows the script editor, the tall one the OpenRGB device picker.
        if (name is "actions" or "actions-full")
        {
            vm.SelectedProfile.Actions[name == "actions" ? 0 : 1].IsExpanded = true;
        }

        if (page == SettingsPage.About)
        {
            vm.CheckUpdatesCommand.Execute(null);
        }

        // "-full" pages are tall enough to show the whole tab.
        WindowChrome.DrawsOwnTitleBar = false;
        // The README shot is tall enough to show the whole Hotkeys tab without a scroll bar.
        var height = readme ? 880 : name.EndsWith("-full", StringComparison.Ordinal) ? 1400 : 760;
        var window = new SettingsWindow { DataContext = vm, Width = 1080, Height = height };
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

        var file = Path.Combine(output, readme ? $"settings-{theme}.png".ToLowerInvariant() : $"{theme}-{name}.png".ToLowerInvariant());
        if (readme)
        {
            RenderReadmeImage(window, theme == ThemeVariant.Dark, file);
        }
        else
        {
            window.CaptureRenderedFrame()?.Save(file, PngBitmapEncoderOptions.Default);
        }

        Console.WriteLine(file);
        window.Close();
    }

    if (!readme)
    {
        RenderSetup(output, theme);
    }
}

// Each page of the first-run setup, as "<theme>-setup-<page>.png", then the welcome page of
// someone coming from 1.x ("-upgrade") and of a Windows setup that offers to import it ("-import").
static void RenderSetup(string output, ThemeVariant theme)
{
    var steps = new SetupViewModel(new PreviewHost(), SetupConfig()).Steps.Select(s => s.Step).ToList();
    foreach (var step in steps)
    {
        RenderSetupPage(output, $"{theme}-setup-{step}", new PreviewHost(), step);
    }

    RenderSetupPage(output, $"{theme}-setup-upgrade", new PreviewHost { Migration = SampleMigration() }, SetupStep.Welcome);
    RenderSetupPage(output, $"{theme}-setup-upgrade-legacy", new PreviewHost { Migration = SampleMigration(), IsWindows = true, LegacyApp = new(IsRunning: true, StartsAtSignIn: true) }, SetupStep.Welcome);
    RenderSetupPage(output, $"{theme}-setup-import", new PreviewHost { IsWindows = true }, SetupStep.Welcome);
}

static void RenderSetupPage(string output, string name, PreviewHost host, SetupStep step)
{
    var vm = new SetupViewModel(host, SetupConfig());
    vm.Resume(step, step);
    var window = new SetupWindow { DataContext = vm, Width = 960, Height = 700 };
    window.Show();
    for (var i = 0; i < 40; i++)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    var file = Path.Combine(output, name.ToLowerInvariant() + ".png");
    window.CaptureRenderedFrame()?.Save(file, PngBitmapEncoderOptions.Default);
    Console.WriteLine(file);
    window.Close();
    vm.Dispose();
}

static MigrationReport SampleMigration()
{
    var report = new MigrationReport { FromVersion = "1.3.5" };
    report.Notes.Add(new MigrationNote(MigrationNoteKind.Warning, "Gaming", "Hotkey 'XButton3 & F13' for Default couldn't be converted (unknown key); please record it again."));
    report.Notes.Add(new MigrationNote(MigrationNoteKind.Unsupported, "Gaming", "Only one Aura Sync action per profile is supported (as in v1); the extra one was dropped."));
    return report;
}

// A new config, part way through the setup: a hotkey recorded, every kind of feedback on.
static AppConfig SetupConfig()
{
    var config = AppConfig.CreateDefault();
    var profile = config.Profiles[0];
    profile.Microphones[0].MuteHotkey = AhkHotkeyParser.Parse("^!m");
    profile.Sound.Enabled = true;
    profile.Osd.Enabled = true;
    profile.Overlay.Enabled = true;
    return config;
}

// The window at twice the size (sharp on high-DPI screens), with rounded corners, a faint outline
// and a soft shadow, on a transparent background so it suits GitHub's light and dark themes.
static void RenderReadmeImage(Window window, bool dark, string file)
{
    const double Scale = 2, Pad = 48, Radius = 12;
    var size = window.ClientSize;
    var content = new RenderTargetBitmap(new PixelSize((int)(size.Width * Scale), (int)(size.Height * Scale)), new Vector(96 * Scale, 96 * Scale));
    content.Render(window);

    // Composed at 96 DPI under a 2x transform: drawing a 2x render target, or a box shadow, inside
    // another 2x render target mixes up pixels and layout units.
    using var stream = new MemoryStream();
    content.Save(stream, PngBitmapEncoderOptions.Default);
    stream.Position = 0;
    var shot = new Bitmap(stream);

    var frame = new Panel
    {
        Width = size.Width,
        Height = size.Height,
        Children =
        {
            new Border
            {
                CornerRadius = new CornerRadius(Radius),
                Background = Brushes.Black,
                BoxShadow = BoxShadows.Parse(dark ? "0 16 40 0 #8C000000, 0 2 8 0 #59000000" : "0 16 40 0 #33000000, 0 2 8 0 #1F000000"),
            },
            new Border
            {
                CornerRadius = new CornerRadius(Radius),
                ClipToBounds = true,
                Child = new Image { Source = shot, Width = size.Width, Height = size.Height },
            },
            new Border
            {
                CornerRadius = new CornerRadius(Radius),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(dark ? Color.Parse("#1FFFFFFF") : Color.Parse("#1F000000")),
            },
        },
    };
    // Room for the shadow, which falls mostly downwards.
    var padded = new Border { Padding = new Thickness(Pad, Pad * 0.75, Pad, Pad * 1.25), Child = frame };
    var root = new LayoutTransformControl { LayoutTransform = new ScaleTransform(Scale, Scale), Child = padded };
    var total = new Size((size.Width + (Pad * 2)) * Scale, (size.Height + (Pad * 2)) * Scale);
    root.Measure(total);
    root.Arrange(new Rect(total));
    using var image = new RenderTargetBitmap(new PixelSize((int)total.Width, (int)total.Height));
    image.Render(root);
    image.Save(file, PngBitmapEncoderOptions.Default);
}

static AppConfig SampleConfig()
{
    var config = AppConfig.CreateDefault();
    var p = config.Profiles[0];
    p.Microphones[0] = new MicrophoneConfig
    {
        Device = DeviceSelector.Named("Headset Microphone (Razer Barracuda X)"),
        Mode = HotkeyMode.Auto,
        HoldAction = HoldAction.Unmute,
        MuteHotkey = AhkHotkeyParser.Parse("~*RShift"),
    };
    p.Sound.Enabled = true;
    p.Osd.Enabled = true;
    p.Overlay.Enabled = true;
    p.AfkTimeoutMs = 90_000;
    p.AfkTrigger = AfkTrigger.NoInputAndSilence;
    p.LinkedApps = [new AppMatcher("discord")];
    p.AutoExitApps = [new AppMatcher("VALORANT-Win64-Shipping.exe")];
    p.Actions = [new ShellActionConfig { Shell = "bash", Script = "notify-send \"Mic $MICMUTE_MIC_STATE\"" }, new OpenRgbActionConfig
    {
        Devices = [new() { Name = "Corsair K70 RGB PRO", Zones = ["Keyboard", "Logo"] }, new() { Name = "Logitech G502 HERO" }, new() { Name = "SteelSeries QcK Prism" }],
    }];
    var gaming = ProfileConfig.CreateDefault("Gaming");
    gaming.Microphones[0].Mode = HotkeyMode.PushToTalk;
    gaming.Microphones[0].MuteHotkey = new HotkeyDefinition { Keys = [Key.GamepadRightShoulder, Key.GamepadSouth], Passthrough = true, Gamepad = GamepadLayout.PlayStation };
    gaming.LinkedGamepads = [new GamepadMatcher { Name = "DualSense Wireless Controller", Id = "054c:0ce6" }];
    config.Profiles.Add(gaming);
    var meetings = ProfileConfig.CreateDefault("Meetings");
    meetings.LinkedGamepads = [new GamepadMatcher { Name = "Pro Controller", Id = "057e:2009" }];
    config.Profiles.Add(meetings);
    return config;
}