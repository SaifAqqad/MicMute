using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>
/// Read only to upgrade earlier configs, which had PowerShell actions apart from shell scripts.
/// <see cref="ProfileConfig.Normalize"/> turns each into a <see cref="ShellActionConfig"/> run with
/// powershell or pwsh, so it's never written back.
/// </summary>
public sealed class PowershellActionConfig : ActionConfig
{
    public const string TypeName = "Powershell";

    protected override string TypeNameCore => TypeName;

    public string Script { get; set; } = string.Empty;

    public PowershellEdition Edition { get; set; } = PowershellEdition.Auto;

    /// <summary>The same script as a shell action. "powershell" runs pwsh outside Windows, as Auto did.</summary>
    public ShellActionConfig ToShellAction() => new()
    {
        Shell = Edition == PowershellEdition.Pwsh ? "pwsh" : "powershell",
        Script = Script,
        Enabled = Enabled,
    };
}