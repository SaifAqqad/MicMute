// Renders MicMute's windows headlessly to PNG files for design review:
//   dotnet run --project tools/MicMute.Preview -- <output-dir>
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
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
        var window = new SettingsWindow { DataContext = vm, Width = 1080, Height = 740 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault() is { } tabs)
            tabs.SelectedIndex = tab;
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        var file = Path.Combine(output, $"{theme}-{name}.png".ToLowerInvariant());
        frame?.Save(file);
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

internal sealed class PreviewHost : ISettingsHost
{
    public string Version => "2.0.0-alpha.1";
    public string ConfigPath => "/home/you/.config/micmute/config.json";
    public string PlatformName => "Linux · GNOME";
    public KeyDisplayStyle KeyStyle => KeyDisplayStyle.Default;
    public bool IsWindows => false;
    public bool IsLinux => true;
    public bool IsMacOS => false;
    public MicState CurrentState => MicState.Muted;
    public string ActiveProfile => "Default";
    public bool AutostartEnabled => true;
    public bool AutostartElevated => false;
    public bool SupportsElevatedAutostart => false;
    public event Action? StatusChanged { add { } remove { } }
    public IReadOnlyList<DeviceOption> GetMicrophoneOptions() =>
    [
        new(DeviceSelector.Default, "Default microphone"),
        new(DeviceSelector.All, "All microphones"),
        new(DeviceSelector.Named("Headset Microphone (Razer Barracuda X)"), "Headset Microphone (Razer Barracuda X)"),
        new(DeviceSelector.Named("AmazonBasics Desktop Mini Mic"), "AmazonBasics Desktop Mini Mic"),
    ];
    public IReadOnlyList<string> GetOutputDevices() => ["Speakers (Realtek Audio)", "Headphones"];
    public IReadOnlyList<AppOption> GetRunningApps(bool includeBackground) => [new("discord", "Discord (discord)"), new("firefox", "Firefox (firefox)")];
    public string? ExplainUnsupported(HotkeyDefinition hotkey) => null;
    public IDisposable StartRecording(Action<Key, bool> onKey) => new Nothing();
    public void Save(AppConfig config) { }
    public void ToggleMicrophone() { }
    public string? SetAutostart(bool enabled, bool elevated) => null;
    public IReadOnlyList<PermissionItem> GetPermissions() =>
    [
        new("input", "Hotkeys: Desktop shortcuts", "Using your desktop's global shortcuts", PermissionStatus.Ok),
        new("evdev", "Direct input access", "Lets every hotkey work on Wayland, including single modifiers and mouse buttons.", PermissionStatus.Recommended, "Grant access"),
        new("gnome-extension", "MicMute GNOME extension", "Adds GNOME's own OSD, an overlay above fullscreen apps and linked-app detection.", PermissionStatus.Recommended, "Install"),
        new("tray", "Tray icon", "Your panel shows MicMute's tray icon.", PermissionStatus.Ok),
        new("openrgb", "OpenRGB", "Start OpenRGB with its SDK server enabled to use RGB lighting actions.", PermissionStatus.Info, "Get OpenRGB"),
    ];
    public Task RunPermissionActionAsync(string id) => Task.CompletedTask;
    public void OpenConfigFile() { }
    public void OpenUrl(string url) { }
    public void OpenLogs() { }
    public Task<ScreenPosition?> PickOsdPositionAsync(OsdConfig osd, bool dark) => Task.FromResult<ScreenPosition?>(null);
    public MigrationReport? TakeMigrationReport() => null;
    public Task<string?> CheckForUpdatesAsync() => Task.FromResult<string?>(null);
    private sealed class Nothing : IDisposable { public void Dispose() { } }
}
