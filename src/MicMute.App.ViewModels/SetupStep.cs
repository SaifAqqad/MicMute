namespace MicMute.App.ViewModels;

/// <summary>The pages of the first-run setup, in order.</summary>
public enum SetupStep
{
    Welcome,
    Permissions,
    Microphone,
    Hotkey,

    /// <summary>GNOME: the Shell extension, unless it's already running.</summary>
    GnomeExtension,
    Feedback,
    Startup,
    Done,
}