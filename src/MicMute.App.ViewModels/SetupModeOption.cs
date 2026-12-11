using MicMute.Core.Config;

namespace MicMute.App.ViewModels;

/// <summary>A hotkey mode as the setup offers it: a card with its name, a few words on it and maybe a badge.</summary>
/// <param name="ShortDescription">Replaces the mode's own description where that is long.</param>
public sealed record SetupModeOption(Choice<HotkeyMode> Choice, bool IsRecommended, string? ShortDescription = null)
{
    public HotkeyMode Mode => Choice.Value;

    public string Label => Choice.Label;

    public string? Description => ShortDescription ?? Choice.Description;
}