using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeShell : IAppShell
{
    public List<string> Calls { get; } = [];

    public void ShowSettings(string? page = null) => Calls.Add($"settings:{page}");

    public void ShowAbout(bool checkForUpdates = false) => Calls.Add($"about:{checkForUpdates}");

    public void ShowLogs() => Calls.Add("logs");

    public void OpenConfigFile() => Calls.Add("config");

    public void OpenHelp() => Calls.Add("help");

    public void Exit(int exitCode = 0) => Calls.Add($"exit:{exitCode}");
}