using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>An action run whenever a microphone's state changes.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "Type", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(ProgramActionConfig), ProgramActionConfig.TypeName)]
[JsonDerivedType(typeof(PowershellActionConfig), PowershellActionConfig.TypeName)]
[JsonDerivedType(typeof(ShellActionConfig), ShellActionConfig.TypeName)]
[JsonDerivedType(typeof(AuraSyncActionConfig), AuraSyncActionConfig.TypeName)]
[JsonDerivedType(typeof(OpenRgbActionConfig), OpenRgbActionConfig.TypeName)]
public abstract class ActionConfig
{
    /// <summary>The "Type" discriminator value (written by the serializer, not a JSON property).</summary>
    [JsonIgnore]
    public string Type => TypeNameCore;

    protected abstract string TypeNameCore { get; }

    /// <summary>Disabled actions are kept but not run.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>Runs a program with arguments (variables like ${microphone.state} are substituted).</summary>
public sealed class ProgramActionConfig : ActionConfig
{
    public const string TypeName = "Program";

    protected override string TypeNameCore => TypeName;

    public string Program { get; set; } = string.Empty;

    public string Args { get; set; } = string.Empty;
}

public enum PowershellEdition
{
    /// <summary>Windows PowerShell 5.1 on Windows, pwsh elsewhere.</summary>
    Auto,

    /// <summary>Windows PowerShell 5.1 (powershell.exe).</summary>
    WindowsPowershell,

    /// <summary>PowerShell 7+ (pwsh).</summary>
    Pwsh,
}

/// <summary>Runs a PowerShell script. v1 stored it Base64 (UTF-16LE) encoded; v2 stores plain text.</summary>
public sealed class PowershellActionConfig : ActionConfig
{
    public const string TypeName = "Powershell";

    protected override string TypeNameCore => TypeName;

    public string Script { get; set; } = string.Empty;

    public PowershellEdition Edition { get; set; } = PowershellEdition.Auto;
}

/// <summary>Runs a script with a Unix shell (or cmd on Windows).</summary>
public sealed class ShellActionConfig : ActionConfig
{
    public const string TypeName = "Shell";

    protected override string TypeNameCore => TypeName;

    /// <summary>sh, bash, zsh, fish or cmd. Empty = sh (or cmd on Windows).</summary>
    public string Shell { get; set; } = string.Empty;

    public string Script { get; set; } = string.Empty;
}

/// <summary>Sets ASUS Aura Sync devices to a color (falls back to OpenRGB where the Aura SDK isn't available).</summary>
public sealed class AuraSyncActionConfig : ActionConfig
{
    public const string TypeName = "AuraSync";

    protected override string TypeNameCore => TypeName;

    public string MuteColor { get; set; } = "#FF572D";

    public string UnmuteColor { get; set; } = "#FF572D";
}

/// <summary>Sets OpenRGB devices to a color.</summary>
public sealed class OpenRgbActionConfig : ActionConfig
{
    public const string TypeName = "OpenRGB";

    protected override string TypeNameCore => TypeName;

    public string MuteColor { get; set; } = "#DC3545";

    public string UnmuteColor { get; set; } = "#007BFF";

    /// <summary>Only devices whose name contains this text; empty = all devices.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeviceFilter { get; set; }
}
