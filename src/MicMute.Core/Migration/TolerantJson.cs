using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MicMute.Core.Migration;

/// <summary>
/// Lenient accessors for configs written by AutoHotkey: object keys are case-insensitive,
/// numbers may be strings ("48"), booleans are 0/1, and empty objects may appear as [] or {}.
/// </summary>
internal static class TolerantJson
{
    public static JsonNode? Get(this JsonObject? obj, string name)
    {
        if (obj is null)
        {
            return null;
        }

        if (obj.TryGetPropertyValue(name, out var exact))
        {
            return exact;
        }

        foreach (var (key, value) in obj)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }
        return null;
    }

    public static bool Has(this JsonObject? obj, string name) =>
        obj is not null && obj.Any(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase));

    public static JsonObject? GetObject(this JsonObject? obj, string name) => obj.Get(name) as JsonObject;

    /// <summary>Returns array items; a lone object/scalar becomes a one-item list, {} / null become empty.</summary>
    public static List<JsonNode> GetList(this JsonObject? obj, string name) => obj.Get(name) switch
    {
        JsonArray array => array.Where(n => n is not null).Select(n => n!).ToList(),
        JsonObject o when o.Count == 0 => [],
        JsonObject o when o.All(p => int.TryParse(p.Key, out _)) => o.OrderBy(p => int.Parse(p.Key, CultureInfo.InvariantCulture))
            .Where(p => p.Value is not null).Select(p => p.Value!).ToList(),
        JsonNode node => [node],
        null => [],
    };

    public static string? GetString(this JsonObject? obj, string name) => AsString(obj.Get(name));

    public static double? GetDouble(this JsonObject? obj, string name) => AsDouble(obj.Get(name));

    public static long? GetLong(this JsonObject? obj, string name) =>
        AsDouble(obj.Get(name)) is { } d ? (long)Math.Round(d) : null;

    public static int? GetInt(this JsonObject? obj, string name) =>
        AsDouble(obj.Get(name)) is { } d ? (int)Math.Round(d) : null;

    public static bool? GetBool(this JsonObject? obj, string name) => AsBool(obj.Get(name));

    public static string? AsString(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return null;
        }

        return value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.Number => value.ToJsonString(),
            JsonValueKind.True => "1",
            JsonValueKind.False => "0",
            _ => null,
        };
    }

    public static double? AsDouble(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return null;
        }

        switch (value.GetValueKind())
        {
            case JsonValueKind.Number:
                return value.GetValue<double>();
            case JsonValueKind.String:
                var text = value.GetValue<string>().Trim();
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
            case JsonValueKind.True:
                return 1;
            case JsonValueKind.False:
                return 0;
            default:
                return null;
        }
    }

    public static bool? AsBool(JsonNode? node)
    {
        if (node is JsonValue value && value.GetValueKind() == JsonValueKind.String)
        {
            var text = value.GetValue<string>().Trim();
            if (bool.TryParse(text, out var b))
            {
                return b;
            }
        }
        return AsDouble(node) is { } d ? d != 0 : null;
    }
}