using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

/// <summary>A microphone action (Program / PowerShell / Shell / Aura Sync / OpenRGB).</summary>
public sealed partial class ActionViewModel(ActionConfig config, ISettingsHost host, Action changed, Action<ActionViewModel> remove) : ObservableObject
{
    public ActionConfig Config { get; } = config;

    public static IReadOnlyList<ActionVariable> Variables { get; } =
    [
        new("${microphone.name}", "The microphone's short name"),
        new("${microphone.fullName}", "The microphone's full device name"),
        new("${microphone.state}", "“Muted” or “Online”"),
        new("${microphone.isMuted}", "true or false"),
        new("${microphone.hotkeyTriggered}", "true when a hotkey caused the change"),
    ];

    /// <summary>Collapsed cards show only the summary line.</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    [RelayCommand]
    private async Task BrowseProgram()
    {
        var file = await host.PickFileAsync("Choose a program", "Programs", host.IsWindows ? ["*.exe", "*.bat", "*.cmd", "*.ps1"] : ["*"]);
        if (file is not null)
        {
            Program = file;
        }
    }

    private IRelayCommand? _remove;

    public IRelayCommand Remove => _remove ??= new RelayCommand(() => remove(this));

    public string Kind => Config switch
    {
        ProgramActionConfig => "Run a program",
        PowershellActionConfig => "PowerShell script",
        ShellActionConfig => "Shell script",
        AuraSyncActionConfig => "ASUS Aura Sync lighting",
        OpenRgbActionConfig => "OpenRGB lighting",
        _ => Config.Type,
    };

    public string Summary => Config switch
    {
        ProgramActionConfig p => string.IsNullOrWhiteSpace(p.Program) ? "No program chosen yet" : Path.GetFileName(p.Program) + (p.Args.Length > 0 ? " " + p.Args : string.Empty),
        PowershellActionConfig ps => FirstLine(ps.Script),
        ShellActionConfig sh => $"{(string.IsNullOrEmpty(sh.Shell) ? "sh" : sh.Shell)} · {FirstLine(sh.Script)}",
        AuraSyncActionConfig or OpenRgbActionConfig => "Changes your RGB lighting to match the microphone",
        _ => string.Empty,
    };

    public bool IsProgram => Config is ProgramActionConfig;

    public bool IsScript => Config is PowershellActionConfig or ShellActionConfig;

    public bool IsLighting => Config is AuraSyncActionConfig or OpenRgbActionConfig;

    public bool HasShell => Config is ShellActionConfig;

    public bool Enabled
    {
        get => Config.Enabled;
        set
        {
            if (SetProperty(Config.Enabled, value, Config, (c, v) => c.Enabled = v))
            {
                changed();
            }
        }
    }

    public string Program
    {
        get => (Config as ProgramActionConfig)?.Program ?? string.Empty;
        set => Update<ProgramActionConfig>(c => c.Program = value);
    }

    public string Args
    {
        get => (Config as ProgramActionConfig)?.Args ?? string.Empty;
        set => Update<ProgramActionConfig>(c => c.Args = value);
    }

    public string Script
    {
        get => Config switch { PowershellActionConfig p => p.Script, ShellActionConfig s => s.Script, _ => string.Empty };
        set
        {
            if (Config is PowershellActionConfig p)
            {
                p.Script = value;
            }
            else if (Config is ShellActionConfig s)
            {
                s.Script = value;
            }

            Changed();
        }
    }

    public string Shell
    {
        get => (Config as ShellActionConfig)?.Shell ?? string.Empty;
        set => Update<ShellActionConfig>(c => c.Shell = value);
    }

    public string MuteColor
    {
        get => Config switch { AuraSyncActionConfig a => a.MuteColor, OpenRgbActionConfig o => o.MuteColor, _ => "#DC3545" };
        set
        {
            if (Config is AuraSyncActionConfig a)
            {
                a.MuteColor = value;
            }
            else if (Config is OpenRgbActionConfig o)
            {
                o.MuteColor = value;
            }

            Changed();
        }
    }

    public string UnmuteColor
    {
        get => Config switch { AuraSyncActionConfig a => a.UnmuteColor, OpenRgbActionConfig o => o.UnmuteColor, _ => "#007BFF" };
        set
        {
            if (Config is AuraSyncActionConfig a)
            {
                a.UnmuteColor = value;
            }
            else if (Config is OpenRgbActionConfig o)
            {
                o.UnmuteColor = value;
            }

            Changed();
        }
    }

    private void Update<T>(Action<T> update)
        where T : ActionConfig
    {
        if (Config is T typed)
        {
            update(typed);
            Changed();
        }
    }

    private void Changed()
    {
        OnPropertyChanged(string.Empty);
        changed();
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith('#')) ?? "(empty)";
        return line.Length > 60 ? line[..57] + "…" : line;
    }
}