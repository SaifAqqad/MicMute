namespace MicMute.App.ViewModels;

/// <summary>What is left of MicMute 1.x on this computer (Windows, where it ran).</summary>
/// <param name="IsRunning">It runs now, and reacts to the same hotkeys.</param>
/// <param name="StartsAtSignIn">Its startup task or shortcut would start it again at sign-in.</param>
public readonly record struct LegacyAppStatus(bool IsRunning, bool StartsAtSignIn)
{
    public bool IsPresent => IsRunning || StartsAtSignIn;
}