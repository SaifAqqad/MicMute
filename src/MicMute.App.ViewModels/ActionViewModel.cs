using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

/// <summary>A microphone action (Program / Script / Aura Sync / OpenRGB).</summary>
public sealed partial class ActionViewModel(ActionConfig config, ISettingsHost host, Action changed, Action<ActionViewModel> remove) : ObservableObject
{
    public ActionConfig Config { get; } = config;

    public static IReadOnlyList<ActionVariable> Variables =>
    [
        new("${microphone.name}", "MICMUTE_MIC_NAME", Localizer.Current.Get(StringsKeys.actions_variable_name)),
        new("${microphone.fullName}", "MICMUTE_MIC_FULLNAME", Localizer.Current.Get(StringsKeys.actions_variable_fullName)),
        new("${microphone.state}", "MICMUTE_MIC_STATE", Localizer.Current.Get(StringsKeys.actions_variable_state)),
        new("${microphone.isMuted}", "MICMUTE_MIC_ISMUTED", Localizer.Current.Get(StringsKeys.actions_variable_isMuted)),
        new("${microphone.hotkeyTriggered}", "MICMUTE_HOTKEY_TRIGGERED", Localizer.Current.Get(StringsKeys.actions_variable_hotkeyTriggered)),
    ];

    /// <summary>Collapsed cards show only the summary line.</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    [RelayCommand]
    private async Task BrowseProgram()
    {
        var file = await host.PickFileAsync(Localizer.Current.Get(StringsKeys.actions_chooseProgram), Localizer.Current.Get(StringsKeys.actions_programFiles), host.IsWindows ? ["*.exe", "*.bat", "*.cmd", "*.ps1"] : ["*"]);
        if (file is not null)
        {
            Program = file;
        }
    }

    private IRelayCommand? _remove;

    public IRelayCommand Remove => _remove ??= new RelayCommand(() => remove(this));

    public string Kind => Config switch
    {
        ProgramActionConfig => Localizer.Current.Get(StringsKeys.actions_program_title),
        ShellActionConfig => Localizer.Current.Get(StringsKeys.actions_script_title),
        AuraSyncActionConfig => Localizer.Current.Get(StringsKeys.actions_aura_kind),
        OpenRgbActionConfig => Localizer.Current.Get(StringsKeys.actions_openRgb_title),
        _ => Config.Type,
    };

    public string Summary => Config switch
    {
        ProgramActionConfig p => string.IsNullOrWhiteSpace(p.Program) ? Localizer.Current.Get(StringsKeys.actions_noProgram) : Path.GetFileName(p.Program) + (p.Args.Length > 0 ? " " + p.Args : string.Empty),
        ShellActionConfig sh => $"{sh.EffectiveShell} · {FirstLine(sh.Script)}",
        AuraSyncActionConfig or OpenRgbActionConfig => Localizer.Current.Get(StringsKeys.actions_lightingSummary),
        _ => string.Empty,
    };

    public bool IsProgram => Config is ProgramActionConfig;

    public bool IsScript => Config is ShellActionConfig;

    public bool IsLighting => Config is AuraSyncActionConfig or OpenRgbActionConfig;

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
        get => (Config as ShellActionConfig)?.Script ?? string.Empty;
        set => Update<ShellActionConfig>(c => c.Script = value);
    }

    private static readonly string[] WindowsShells = ["powershell", "pwsh", "cmd", "bash"];
    private static readonly string[] UnixShells = ["sh", "bash", "zsh", "fish", "pwsh"];

    /// <summary>
    /// The shells offered under "Run with"; any other program can be typed in. The same list every
    /// time: every edit re-reads all properties, and a new list would reset the selection, which
    /// writes the shell again.
    /// </summary>
    public IReadOnlyList<string> Shells => host.IsWindows ? WindowsShells : UnixShells;

    /// <summary>What an empty "Run with" runs, shown as its placeholder.</summary>
    public string DefaultShell => host.IsWindows ? "cmd" : "sh";

    /// <summary>
    /// Switching shells swaps in the new one's starter script while the old starter script is still
    /// untouched.
    /// </summary>
    public string Shell
    {
        get => (Config as ShellActionConfig)?.Shell ?? string.Empty;
        set => Update<ShellActionConfig>(c =>
        {
            var untouched = string.IsNullOrWhiteSpace(c.Script) || Same(c.Script, StarterScript(c.EffectiveShell));
            c.Shell = value ?? string.Empty;
            if (untouched)
            {
                c.Script = StarterScript(c.EffectiveShell);
            }
        });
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

    /// <summary>The script a new action starts with for this shell.</summary>
    public static string StarterScript(string shell) => Path.GetFileNameWithoutExtension(shell.Trim()).ToLowerInvariant() switch
    {
        "powershell" or "pwsh" => ProfileViewModel.DefaultPowershell,
        "cmd" => ProfileViewModel.DefaultCmd,
        _ => ProfileViewModel.DefaultShell,
    };

    // The script box may have changed the line endings.
    private static bool Same(string a, string b) => a.ReplaceLineEndings("\n").Trim() == b.ReplaceLineEndings("\n").Trim();

    private static string FirstLine(string text)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith('#')) ?? Localizer.Current.Get(StringsKeys.actions_emptyScript);
        return line.Length > 60 ? line[..57] + "…" : line;
    }
}