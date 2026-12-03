using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>Runs a PowerShell script. v1 stored it Base64 (UTF-16LE) encoded; v2 stores plain text.</summary>
public sealed class PowershellActionConfig : ActionConfig
{
    public const string TypeName = "Powershell";

    protected override string TypeNameCore => TypeName;

    public string Script { get; set; } = string.Empty;

    public PowershellEdition Edition { get; set; } = PowershellEdition.Auto;
}
