using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Platform.MacOS.Shell;
using MicMute.Platform.Windows.Shell;

namespace MicMute.App.Services;

/// <summary>The interface language: the configured one, or the best match for the system's.</summary>
internal sealed partial class AppHost
{
    /// <summary>
    /// Switches to the language <paramref name="configured"/> names (null: the system's); true if it
    /// changed. On the UI thread, like every culture change of the localizer.
    /// </summary>
    private static bool ApplyLanguage(string? configured)
    {
        var before = InterfaceLanguage.Current;
        InterfaceLanguage.Set(configured ?? LanguageMatcher.Match(SystemLanguages())?.Code);
        if (InterfaceLanguage.Current == before)
        {
            return false;
        }

        Log.Info(Source, $"Interface language: {InterfaceLanguage.Current.EnglishName}");
        return true;
    }

    /// <summary>The system's preferred interface languages, most preferred first.</summary>
    private static IReadOnlyList<string> SystemLanguages()
    {
        if (OperatingSystem.IsWindows())
        {
            return WindowsLanguages.Preferred();
        }

        if (OperatingSystem.IsMacOS())
        {
            return MacLanguages.Preferred();
        }

        return LanguageMatcher.FromPosixEnvironment(Environment.GetEnvironmentVariable);
    }
}