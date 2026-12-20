#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class AgentEditJsonTests
{
    [Fact]
    public void OneBadEditAmongGoodOnes()
    {
        const string json = """
            { "intents": [ { "id": "i1", "description": "Rename" } ],
              "edits": [
                { "intentId": "i1", "find": "Seller", "replace": "Supplier" },
                { "intentId": "i1", "replace": "Customer" },
                { "intentId": "i1", "find": "Buyer", "replace": "Customer" } ] }
            """;

        var result = AgentEditJson.Parse(json);

        Assert.Equal(["Seller", "Buyer"], result.Edits.Select(e => e.Find));
        var error = Assert.Single(result.Errors);
        Assert.Equal("$.edits[1]", error.Path);
        Assert.Contains("find", error.Message);
        Assert.True(result.HasErrors);
        Assert.Equal("i1", Assert.Single(result.Intents).Id);
    }

    [Theory]
    [InlineData("Sure! Here are the edits:")]
    [InlineData("")]
    [InlineData("{ \"edits\": [ ")]
    public void NotJson(string json)
    {
        var result = AgentEditJson.Parse(json);

        Assert.Empty(result.Edits);
        Assert.Empty(result.Intents);
        Assert.Equal("$", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void BareArray()
    {
        var result = AgentEditJson.Parse("""[ { "intentId": "i1", "find": "a", "replace": "b", "id": "x1", "choiceKey": "k" } ]""");

        var edit = Assert.Single(result.Edits);
        Assert.Equal(new AgentEdit("i1", "a", "b") { Id = "x1", ChoiceKey = "k" }, edit);
        Assert.Empty(result.Intents);
        Assert.False(result.HasErrors);
    }

    [Theory]
    [InlineData("\"one\"", "one")]
    [InlineData("\"ONE\"", "one")]
    [InlineData("\"all\"", "all")]
    [InlineData("3", "3")]
    [InlineData("\"2\"", "2")]
    [InlineData("null", "one")]
    public void OccurrenceForms(string occurrence, string expected)
    {
        var result = AgentEditJson.Parse($$"""[ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": {{occurrence}} } ]""");

        Assert.Empty(result.Errors);
        Assert.Equal(expected, Assert.Single(result.Edits).Occurrence.ToString());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("\"first\"")]
    [InlineData("true")]
    public void InvalidOccurrences(string occurrence)
    {
        var result = AgentEditJson.Parse($$"""[ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": {{occurrence}} } ]""");

        Assert.Empty(result.Edits);
        Assert.Equal("$[0].occurrence", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void Intents()
    {
        const string json = """
            { "intents": [
                { "id": "i1", "description": "Rename", "rationale": "Defined term", "cohesion": "divisible",
                  "requires": ["i2"], "producer": "agent", "within": [ { "find": "2.3", "after": " Payment", "occurrence": 1 } ] },
                { "id": "i2", "description": "Other", "cohesion": "atomic" },
                { "description": "No id" },
                { "id": "i4", "description": "Bad cohesion", "cohesion": "loose" } ],
              "edits": [] }
            """;

        var result = AgentEditJson.Parse(json);

        Assert.Equal(["i1", "i2"], result.Intents.Select(i => i.Id));
        var i1 = result.Intents[0];
        Assert.Equal(new Intent("i1", "Rename")
        {
            Rationale = "Defined term",
            Cohesion = Cohesion.Divisible,
            Requires = ["i2"],
            Producer = "agent",
            Within = [new RegionAnchor("2.3") { After = " Payment", Occurrence = Occurrence.Nth(1) }],
        }, i1);
        Assert.Equal(["$.intents[2]", "$.intents[3].cohesion"], result.Errors.Select(e => e.Path));
    }

    [Fact]
    public void AMissingDescriptionIsEmpty()
    {
        var result = AgentEditJson.Parse("""{ "intents": [ { "id": "i1" } ], "edits": [] }""");

        Assert.Equal("", Assert.Single(result.Intents).Description);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("""{ "intents": [] }""", "$.edits")]
    [InlineData("""{ "edits": {} }""", "$.edits")]
    [InlineData("""{ "intents": {}, "edits": [] }""", "$.intents")]
    [InlineData("42", "$")]
    [InlineData("""[ 42 ]""", "$[0]")]
    [InlineData("""[ { "intentId": "i1", "find": "", "replace": "b" } ]""", "$[0].find")]
    [InlineData("""[ { "intentId": "i1", "find": "a", "replace": 7 } ]""", "$[0].replace")]
    [InlineData("""[ { "intentId": "i1", "find": "a" } ]""", "$[0]")]
    [InlineData("""[ { "intentId": "", "find": "a", "replace": "b" } ]""", "$[0].intentId")]
    [InlineData("""[ { "intentId": "i1", "find": "a", "replace": "b", "before": 1 } ]""", "$[0].before")]
    [InlineData("""{ "intents": [ { "id": "i1", "requires": "i2" } ], "edits": [] }""", "$.intents[0].requires")]
    public void Errors(string json, string path)
        => Assert.Equal(path, Assert.Single(AgentEditJson.Parse(json).Errors).Path);

    [Fact]
    public void UnknownPropertiesAndNullOptionalsAreIgnored()
    {
        var result = AgentEditJson.Parse("""
            { "version": 2, "intents": [ { "id": "i1", "description": "x", "rationale": null, "tags": [] } ],
              "edits": [ { "intentId": "i1", "find": "a", "replace": "b", "before": null, "after": null, "comment": "c" } ] }
            """);

        Assert.Empty(result.Errors);
        Assert.Equal(new AgentEdit("i1", "a", "b"), Assert.Single(result.Edits));
    }

    [Fact]
    public void ArgumentValidation() => Assert.Throws<ArgumentNullException>(() => AgentEditJson.Parse(null!));

    [Fact]
    public void TheSchemaIsDraft2020WithADescriptionOnEveryProperty()
    {
        using var schema = JsonDocument.Parse(AgentEditJson.Schema);
        Assert.Equal("https://json-schema.org/draft/2020-12/schema", schema.RootElement.GetProperty("$schema").GetString());
        Assert.Equal("object", schema.RootElement.GetProperty("type").GetString());

        var properties = 0;
        foreach (var (path, property) in Properties(schema.RootElement, "$"))
        {
            properties++;
            Assert.True(property.TryGetProperty("description", out var description) && description.GetString()!.Length > 0, $"{path} has no description");
        }
        Assert.True(properties >= 15);
    }

    [Fact]
    public void SchemaAndParserAgree()
    {
        using var schema = JsonDocument.Parse(AgentEditJson.Schema);
        var documents = SchemaCorpus().ToList();
        Assert.True(documents.Count >= 50, $"only {documents.Count} documents");

        foreach (var (name, document) in documents)
        {
            Assert.True(MiniSchema.Validate(schema.RootElement, JsonDocument.Parse(document).RootElement, "$") is null, $"{name} is not valid under the schema: {MiniSchema.Validate(schema.RootElement, JsonDocument.Parse(document).RootElement, "$")}");
            var result = AgentEditJson.Parse(document);
            Assert.True(result.Errors.IsEmpty, $"{name}: {string.Join("; ", result.Errors)}");
        }
    }

    [Theory]
    [InlineData("""{ "intents": [], "edits": [ { "intentId": "i1", "replace": "b" } ] }""")]
    [InlineData("""{ "intents": [], "edits": [ { "intentId": "i1", "find": "", "replace": "b" } ] }""")]
    [InlineData("""{ "intents": [], "edits": [ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": 0 } ] }""")]
    [InlineData("""{ "intents": [], "edits": [ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": "first" } ] }""")]
    [InlineData("""{ "intents": [ { "id": "i1", "description": "x", "cohesion": "loose" } ], "edits": [] }""")]
    [InlineData("""{ "intents": [] }""")]
    public void TheSchemaRejectsWhatTheParserReports(string document)
    {
        using var schema = JsonDocument.Parse(AgentEditJson.Schema);

        Assert.NotNull(MiniSchema.Validate(schema.RootElement, JsonDocument.Parse(document).RootElement, "$"));
        Assert.NotEmpty(AgentEditJson.Parse(document).Errors);
    }

    /// <summary>The checked-in schema documents and the answers of the agents in the agent-edit corpus.</summary>
    private static IEnumerable<(string Name, string Document)> SchemaCorpus()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Corpus");
        foreach (var file in Directory.GetFiles(Path.Combine(root, "AgentEditSchema"), "*.json").Order(StringComparer.Ordinal))
            yield return (Path.GetFileName(file), File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(root, "AgentEdits"), "*.json").Order(StringComparer.Ordinal))
        {
            using var corpusCase = JsonDocument.Parse(File.ReadAllText(file));
            if (corpusCase.RootElement.TryGetProperty("agentEdits", out var edits))
                yield return (Path.GetFileName(file), edits.GetRawText());
        }
    }

    private static IEnumerable<(string Path, JsonElement Property)> Properties(JsonElement schema, string path)
    {
        if (schema.ValueKind != JsonValueKind.Object) yield break;
        if (schema.TryGetProperty("properties", out var properties))
        {
            foreach (var property in properties.EnumerateObject())
            {
                yield return (path + "." + property.Name, property.Value);
                foreach (var nested in Properties(property.Value, path + "." + property.Name))
                    yield return nested;
            }
        }
        if (schema.TryGetProperty("items", out var items))
        {
            foreach (var nested in Properties(items, path + "[]"))
                yield return nested;
        }
        if (schema.TryGetProperty("$defs", out var defs))
        {
            foreach (var def in defs.EnumerateObject())
            {
                foreach (var nested in Properties(def.Value, "#" + def.Name))
                    yield return nested;
            }
        }
    }

    /// <summary>
    /// A validator for the keywords the schema uses (type, properties, required, additionalProperties, items, enum,
    /// minimum, minLength, oneOf, $ref to $defs), enough to check the corpus without a schema library.
    /// </summary>
    private static class MiniSchema
    {
        private static readonly HashSet<string> Known = ["$schema", "$id", "$defs", "$ref", "title", "description", "type", "properties", "required", "additionalProperties", "items", "enum", "minimum", "minLength", "oneOf", "examples", "default"];

        public static string? Validate(JsonElement schema, JsonElement value, string path) => Validate(schema, schema, value, path);

        private static string? Validate(JsonElement root, JsonElement schema, JsonElement value, string path)
        {
            foreach (var keyword in schema.EnumerateObject())
                Assert.Contains(keyword.Name, Known);
            if (schema.TryGetProperty("$ref", out var reference))
                return Validate(root, root.GetProperty("$defs").GetProperty(reference.GetString()!.Substring("#/$defs/".Length)), value, path);
            if (schema.TryGetProperty("oneOf", out var oneOf))
            {
                var matching = oneOf.EnumerateArray().Count(s => Validate(root, s, value, path) is null);
                return matching == 1 ? null : $"{path}: matches {matching} of oneOf";
            }
            if (schema.TryGetProperty("type", out var type))
            {
                var types = type.ValueKind == JsonValueKind.Array ? type.EnumerateArray().Select(t => t.GetString()!).ToArray() : [type.GetString()!];
                if (!types.Any(t => IsType(value, t))) return $"{path}: not {string.Join(" or ", types)}";
            }
            if (schema.TryGetProperty("enum", out var values) && !values.EnumerateArray().Any(v => JsonElement.DeepEquals(v, value)))
                return $"{path}: not in enum";
            if (schema.TryGetProperty("minimum", out var minimum) && value.ValueKind == JsonValueKind.Number && value.GetDouble() < minimum.GetDouble())
                return $"{path}: below minimum";
            if (schema.TryGetProperty("minLength", out var minLength) && value.ValueKind == JsonValueKind.String && value.GetString()!.Length < minLength.GetInt32())
                return $"{path}: too short";
            if (value.ValueKind == JsonValueKind.Object)
            {
                if (schema.TryGetProperty("required", out var required))
                {
                    foreach (var name in required.EnumerateArray())
                    {
                        if (!value.TryGetProperty(name.GetString()!, out _)) return $"{path}: missing {name.GetString()}";
                    }
                }
                var properties = schema.TryGetProperty("properties", out var p) ? p : default;
                foreach (var property in value.EnumerateObject())
                {
                    if (properties.ValueKind == JsonValueKind.Object && properties.TryGetProperty(property.Name, out var propertySchema))
                    {
                        if (Validate(root, propertySchema, property.Value, path + "." + property.Name) is { } error) return error;
                    }
                    else if (schema.TryGetProperty("additionalProperties", out var additional) && additional.ValueKind == JsonValueKind.False)
                    {
                        return $"{path}: unexpected {property.Name}";
                    }
                }
            }
            if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out var items))
            {
                var i = 0;
                foreach (var item in value.EnumerateArray())
                {
                    if (Validate(root, items, item, $"{path}[{i++}]") is { } error) return error;
                }
            }
            return null;
        }

        private static bool IsType(JsonElement value, string type) => type switch
        {
            "object" => value.ValueKind == JsonValueKind.Object,
            "array" => value.ValueKind == JsonValueKind.Array,
            "string" => value.ValueKind == JsonValueKind.String,
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
            "number" => value.ValueKind == JsonValueKind.Number,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "null" => value.ValueKind == JsonValueKind.Null,
            _ => throw new ArgumentException(type),
        };
    }
}
