using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>Runs a program with arguments (variables like ${microphone.state} are substituted).</summary>
public sealed class ProgramActionConfig : ActionConfig
{
    public const string TypeName = "Program";

    protected override string TypeNameCore => TypeName;

    public string Program { get; set; } = string.Empty;

    public string Args { get; set; } = string.Empty;
}
