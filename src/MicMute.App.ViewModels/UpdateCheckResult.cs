namespace MicMute.App.ViewModels;

/// <summary>What an update check found, as shown on the About page.</summary>
/// <param name="Message">Status line for the user.</param>
/// <param name="CanInstall">True when MicMute can download and install the update itself.</param>
public sealed record UpdateCheckResult(string Message, bool CanInstall = false);