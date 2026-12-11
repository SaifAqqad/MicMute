using CommunityToolkit.Mvvm.ComponentModel;

namespace MicMute.App.ViewModels;

/// <summary>One entry of the setup's step list: its number, name and how far the user has got.</summary>
public sealed partial class SetupStepItem(SetupStep step, int number, string title) : ObservableObject
{
    public SetupStep Step { get; } = step;

    public int Number { get; } = number;

    public string Title { get; } = title;

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>Visited and left behind: shown with a check mark.</summary>
    [ObservableProperty]
    public partial bool IsDone { get; set; }

    /// <summary>Visited at least once, so it can be clicked to go back to it.</summary>
    [ObservableProperty]
    public partial bool IsReachable { get; set; }
}