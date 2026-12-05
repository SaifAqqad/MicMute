namespace MicMute.Core.Platform.Shell;

/// <summary>UI entry points the core asks the app to open (implemented by the Avalonia app).</summary>
public interface IAppShell
{
    void ShowSettings(string? page = null);

    void ShowAbout(bool checkForUpdates = false);

    void ShowLogs();

    void OpenConfigFile();

    void OpenHelp();

    /// <summary>Called on the core thread when the user/automation asks MicMute to exit.</summary>
    void Exit(int exitCode = 0);
}