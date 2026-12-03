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
