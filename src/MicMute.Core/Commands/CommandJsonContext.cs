using System.Text.Json.Serialization;

namespace MicMute.Core.Commands;

[JsonSourceGenerationOptions(WriteIndented = false, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CommandRequest))]
[JsonSerializable(typeof(CommandResponse))]
[JsonSerializable(typeof(StatusSnapshot))]
[JsonSerializable(typeof(List<DeviceInfo>))]
[JsonSerializable(typeof(List<string>))]
public sealed partial class CommandJsonContext : JsonSerializerContext;
