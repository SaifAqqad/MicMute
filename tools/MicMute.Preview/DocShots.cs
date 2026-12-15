using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MicMute.App.Controls;
using MicMute.App.Settings;
using MicMute.App.Setup;
using MicMute.App.ViewModels;
using MicMute.Core.Config;

namespace MicMute.Preview;

/// <summary>
/// The website docs' screenshots (website/src/assets/docs): settings sections (a heading and the cards
/// under it) cropped out on their own, whole pages, the sidebar and the setup, at 2x in both themes,
/// as "&lt;theme&gt;-&lt;page&gt;[-&lt;section&gt;].png". Only the ones in <see cref="Used"/> are written.
/// </summary>
internal static class DocShots
{
    private const double Scale = 2;
    private const double Pad = 14;

    /// <summary>The shots the docs show, by name without the theme.</summary>
    private static readonly HashSet<string> Used =
    [
        "setup", "sidebar", "hotkeys-microphone", "controllers-your-controllers", "sound-sound", "sound-on-screen-status",
        "sound-floating-indicator", "apps-switch-profiles-automatically", "apps-games-and-anti-cheat",
        "behavior-when-you-re-away", "actions", "permissions",
    ];

    public static void Render(string output, Func<AppConfig> config, Func<AppConfig> setupConfig)
    {
        var pages = new[]
        {
            ("hotkeys", SettingsPage.Profile, 0), ("sound", SettingsPage.Profile, 1), ("behavior", SettingsPage.Profile, 2),
            ("apps", SettingsPage.Profile, 3), ("actions", SettingsPage.Profile, 4), ("controllers", SettingsPage.Controllers, 0),
            ("app-settings", SettingsPage.General, 0), ("permissions", SettingsPage.Permissions, 0),
        };

        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            Application.Current!.RequestedThemeVariant = theme;
            var prefix = theme == ThemeVariant.Dark ? "dark" : "light";
            foreach (var (name, page, tab) in pages)
            {
                var vm = new SettingsViewModel(new PreviewHost { Docs = true }, config()) { Page = page };
                if (name == "actions")
                {
                    vm.SelectedProfile.Actions[0].IsExpanded = true;
                }

                // Tall enough that nothing scrolls, so every section lays out in full.
                var window = Open(vm, tab, height: 3000);
                var shot = Capture(window);
                var content = window.FindControl<StackPanel>("ContentStack")!;
                Save(shot, Bounds(window, content.Children.Where(c => c.IsVisible)), Path.Combine(output, $"{prefix}-{name}.png"));
                foreach (var header in window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("section") && t.IsEffectivelyVisible))
                {
                    // The Hotkeys tab heads each microphone with its name.
                    var section = name == "hotkeys" ? "microphone" : Slug(header.Text);
                    Save(shot, Bounds(window, Section(header)), Path.Combine(output, $"{prefix}-{name}-{section}.png"));
                }

                window.Close();
                vm.Dispose();
            }

            var sidebar = Open(new SettingsViewModel(new PreviewHost { Docs = true }, config()), tab: 0, height: 560);
            Save(Capture(sidebar), Bounds(sidebar, [sidebar.FindControl<Control>("SidebarPanel")!]), Path.Combine(output, $"{prefix}-sidebar.png"));
            sidebar.Close();

            RenderSetup(Path.Combine(output, $"{prefix}-setup.png"), setupConfig());
        }
    }

    private static SettingsWindow Open(SettingsViewModel vm, int tab, double height)
    {
        WindowChrome.DrawsOwnTitleBar = false;
        var window = new SettingsWindow { DataContext = vm, Width = 1080, Height = height };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault() is { } tabs)
        {
            tabs.SelectedIndex = tab;
        }

        Settle();
        return window;
    }

    /// <summary>Lets transitions and entrance animations finish so the capture shows the resting state.</summary>
    private static void Settle()
    {
        for (var i = 0; i < 40; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>
    /// The window at 2x, reloaded as a plain bitmap so cropping works in pixels. The compositor draws
    /// it, as on screen: rendering the visual tree into a 2x bitmap leaves out the indicator previews.
    /// </summary>
    private static Bitmap Capture(TopLevel window)
    {
        window.SetRenderScaling(Scale);
        Settle();
        using var frame = window.CaptureRenderedFrame()!;
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return new Bitmap(stream);
    }

    /// <summary>
    /// A section heading and what follows it up to the next heading. The heading may sit in a row of
    /// its own (the Hotkeys tab's microphone name and its buttons), so this climbs to the first
    /// vertical stack that has more after it.
    /// </summary>
    private static List<Control> Section(Control header)
    {
        Control node = header;
        while (node.Parent is Control parent)
        {
            if (parent is StackPanel { Orientation: Orientation.Vertical } stack)
            {
                var after = stack.Children.Skip(stack.Children.IndexOf(node) + 1).Where(c => c.IsVisible).ToList();
                if (after.Count > 0)
                {
                    return [node, .. after.TakeWhile(c => !HasSection(c))];
                }
            }

            node = parent;
        }

        return [header];
    }

    private static bool HasSection(Control control) =>
        control.Classes.Contains("section") || control.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Classes.Contains("section"));

    private static Rect Bounds(Visual window, IEnumerable<Control> controls)
    {
        Rect? union = null;
        foreach (var control in controls)
        {
            if (control.TranslatePoint(default, window) is { } origin)
            {
                var rect = new Rect(origin, control.Bounds.Size);
                union = union is { } u ? u.Union(rect) : rect;
            }
        }

        return (union ?? default).Inflate(Pad);
    }

    private static void Save(Bitmap shot, Rect area, string file)
    {
        if (!Used.Contains(Path.GetFileNameWithoutExtension(file).Split('-', 2)[1]))
        {
            return;
        }

        var source = new Rect(area.X * Scale, area.Y * Scale, area.Width * Scale, area.Height * Scale)
            .Intersect(new Rect(0, 0, shot.PixelSize.Width, shot.PixelSize.Height));
        using var target = new RenderTargetBitmap(new PixelSize((int)source.Width, (int)source.Height));
        using (var context = target.CreateDrawingContext())
        {
            context.DrawImage(shot, source, new Rect(source.Size));
        }

        target.Save(file, PngBitmapEncoderOptions.Default);
        Console.WriteLine(file);
    }

    /// <summary>The setup assistant on its hotkey step, as a whole window.</summary>
    private static void RenderSetup(string file, AppConfig config)
    {
        var vm = new SetupViewModel(new PreviewHost { Docs = true }, config);
        vm.Resume(SetupStep.Hotkey, SetupStep.Hotkey);
        var window = new SetupWindow { DataContext = vm, Width = 960, Height = 700 };
        window.Show();
        Settle();
        var shot = Capture(window);
        Save(shot, new Rect(window.ClientSize), file);
        window.Close();
        vm.Dispose();
    }

    private static string Slug(string? text) =>
        string.Join('-', new string([.. (text ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
}