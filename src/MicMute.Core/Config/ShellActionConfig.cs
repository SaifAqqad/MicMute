using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>
/// Runs a script with a shell or PowerShell (shown as "Script"). The type name stays "Shell" so
/// configs saved before PowerShell actions were merged into it still load.
/// </summary>
public sealed class ShellActionConfig : ActionConfig
{
    public const string TypeName = "Shell";

    protected override string TypeNameCore => TypeName;

    /// <summary>
    /// powershell, pwsh, cmd, sh, bash, zsh, fish or any other program that reads a script on stdin.
    /// Empty = sh (cmd on Windows), as configs from before this setting expect.
    /// </summary>
    public string Shell { get; set; } = string.Empty;

    public string Script { get; set; } = string.Empty;

    /// <summary>The shell that runs the script, filling in the default for an empty <see cref="Shell"/>.</summary>
    [JsonIgnore]
    public string EffectiveShell => string.IsNullOrWhiteSpace(Shell) ? (OperatingSystem.IsWindows() ? "cmd" : "sh") : Shell.Trim();
}