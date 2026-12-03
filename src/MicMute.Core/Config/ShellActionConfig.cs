using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>Runs a script with a Unix shell (or cmd on Windows).</summary>
public sealed class ShellActionConfig : ActionConfig
{
    public const string TypeName = "Shell";

    protected override string TypeNameCore => TypeName;

    /// <summary>sh, bash, zsh, fish or cmd. Empty = sh (or cmd on Windows).</summary>
    public string Shell { get; set; } = string.Empty;

    public string Script { get; set; } = string.Empty;
}
