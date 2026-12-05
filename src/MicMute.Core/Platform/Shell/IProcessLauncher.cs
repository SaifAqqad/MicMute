using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Shell;

/// <summary>Runs external processes for actions (replaceable for tests).</summary>
public interface IProcessLauncher
{
    /// <returns>Exit code, or null if it couldn't be started or timed out.</returns>
    Task<int?> RunAsync(string fileName, IReadOnlyList<string> arguments, string? rawArguments, IReadOnlyDictionary<string, string> environment, string? standardInput, TimeSpan timeout, CancellationToken cancellationToken);
}