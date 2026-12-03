using MicMute.Core.Config;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace MicMute.Core.Tests.Config;

/// <summary>
/// config.json points editors at schema/config.schema.json on GitHub, so the committed file has to
/// match the config types. A mismatch rewrites the file and fails once; commit the new version.
/// </summary>
public sealed class ConfigSchemaTests
{
    [Fact]
    public void CommittedSchemaMatchesConfigTypes()
    {
        var path = Path.Combine(RepoRoot(), "schema", "config.schema.json");
        var expected = Generate();
        var actual = File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n").TrimStart('﻿') : null;
        if (actual == expected)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, expected);
        Assert.Fail($"{path} was out of date and has been regenerated. Commit it.");
    }

    [Fact]
    public void SchemaUrlPointsAtTheCommittedFile() =>
        Assert.EndsWith("/main/schema/config.schema.json", new AppConfig().Schema, StringComparison.Ordinal);

    private static string Generate()
    {
        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(ConfigJsonContext.Default.AppConfig, new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
        });
        var root = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["$id"] = new AppConfig().Schema,
            ["title"] = "MicMute configuration",
        };
        foreach (var (key, value) in schema.AsObject().ToList())
        {
            schema.AsObject().Remove(key);
            root[key] = value;
        }

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, IndentSize = 2 }).Replace("\r\n", "\n") + "\n";
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MicMute.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MicMute.slnx not found above " + AppContext.BaseDirectory);
    }
}