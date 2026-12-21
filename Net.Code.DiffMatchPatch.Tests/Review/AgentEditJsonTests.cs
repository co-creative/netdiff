#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class AgentEditJsonTests
{
    [Test]
    public async Task OneBadEditAmongGoodOnes()
    {
        const string json = """
            { "intents": [ { "id": "i1", "description": "Rename" } ],
              "edits": [
                { "intentId": "i1", "find": "Seller", "replace": "Supplier" },
                { "intentId": "i1", "replace": "Customer" },
                { "intentId": "i1", "find": "Buyer", "replace": "Customer" } ] }
            """;

        var result = AgentEditJson.Parse(json);

        await Assert.That(result.Edits.Select(e => e.Find)).IsEquivalentTo(["Seller", "Buyer"], CollectionOrdering.Matching);
        var error = await Assert.That(result.Errors).HasSingleItem();
        await Assert.That(error.Path).IsEqualTo("$.edits[1]");
        await Assert.That(error.Message).Contains("find");
        await Assert.That(result.HasErrors).IsTrue();
        await Assert.That((await Assert.That(result.Intents).HasSingleItem()).Id).IsEqualTo("i1");
    }

    [Test]
    [Arguments("Sure! Here are the edits:")]
    [Arguments("")]
    [Arguments("{ \"edits\": [ ")]
    public async Task NotJson(string json)
    {
        var result = AgentEditJson.Parse(json);

        await Assert.That(result.Edits).IsEmpty();
        await Assert.That(result.Intents).IsEmpty();
        await Assert.That((await Assert.That(result.Errors).HasSingleItem()).Path).IsEqualTo("$");
    }

    [Test]
    public async Task BareArray()
    {
        var result = AgentEditJson.Parse("""[ { "intentId": "i1", "find": "a", "replace": "b", "id": "x1", "choiceKey": "k" } ]""");

        var edit = await Assert.That(result.Edits).HasSingleItem();
        await Assert.That(edit).IsEqualTo(new AgentEdit("i1", "a", "b") { Id = "x1", ChoiceKey = "k" });
        await Assert.That(result.Intents).IsEmpty();
        await Assert.That(result.HasErrors).IsFalse();
    }

    [Test]
    [Arguments("\"one\"", "one")]
    [Arguments("\"ONE\"", "one")]
    [Arguments("\"all\"", "all")]
    [Arguments("3", "3")]
    [Arguments("\"2\"", "2")]
    [Arguments("null", "one")]
    public async Task OccurrenceForms(string occurrence, string expected)
    {
        var result = AgentEditJson.Parse($$"""[ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": {{occurrence}} } ]""");

        await Assert.That(result.Errors).IsEmpty();
        await Assert.That((await Assert.That(result.Edits).HasSingleItem()).Occurrence.ToString()).IsEqualTo(expected);
    }

    [Test]
    [Arguments("0")]
    [Arguments("-1")]
    [Arguments("1.5")]
    [Arguments("\"first\"")]
    [Arguments("true")]
    public async Task InvalidOccurrences(string occurrence)
    {
        var result = AgentEditJson.Parse($$"""[ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": {{occurrence}} } ]""");

        await Assert.That(result.Edits).IsEmpty();
        await Assert.That((await Assert.That(result.Errors).HasSingleItem()).Path).IsEqualTo("$[0].occurrence");
    }

    [Test]
    public async Task Intents()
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

        await Assert.That(result.Intents.Select(i => i.Id)).IsEquivalentTo(["i1", "i2"], CollectionOrdering.Matching);
        var i1 = result.Intents[0];
        await Assert.That(i1).IsEqualTo(new Intent("i1", "Rename")
        {
            Rationale = "Defined term",
            Cohesion = Cohesion.Divisible,
            Requires = ["i2"],
            Producer = "agent",
            Within = [new RegionAnchor("2.3") { After = " Payment", Occurrence = Occurrence.Nth(1) }],
        });
        await Assert.That(result.Errors.Select(e => e.Path)).IsEquivalentTo(["$.intents[2]", "$.intents[3].cohesion"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AMissingDescriptionIsEmpty()
    {
        var result = AgentEditJson.Parse("""{ "intents": [ { "id": "i1" } ], "edits": [] }""");

        await Assert.That((await Assert.That(result.Intents).HasSingleItem()).Description).IsEqualTo("");
        await Assert.That(result.Errors).IsEmpty();
    }

    [Test]
    [Arguments("""{ "intents": [] }""", "$.edits")]
    [Arguments("""{ "edits": {} }""", "$.edits")]
    [Arguments("""{ "intents": {}, "edits": [] }""", "$.intents")]
    [Arguments("42", "$")]
    [Arguments("""[ 42 ]""", "$[0]")]
    [Arguments("""[ { "intentId": "i1", "find": "", "replace": "b" } ]""", "$[0].find")]
    [Arguments("""[ { "intentId": "i1", "find": "a", "replace": 7 } ]""", "$[0].replace")]
    [Arguments("""[ { "intentId": "i1", "find": "a" } ]""", "$[0]")]
    [Arguments("""[ { "intentId": "", "find": "a", "replace": "b" } ]""", "$[0].intentId")]
    [Arguments("""[ { "intentId": "i1", "find": "a", "replace": "b", "before": 1 } ]""", "$[0].before")]
    [Arguments("""{ "intents": [ { "id": "i1", "requires": "i2" } ], "edits": [] }""", "$.intents[0].requires")]
    public async Task Errors(string json, string path)
        => await Assert.That((await Assert.That(AgentEditJson.Parse(json).Errors).HasSingleItem()).Path).IsEqualTo(path);

    [Test]
    public async Task UnknownPropertiesAndNullOptionalsAreIgnored()
    {
        var result = AgentEditJson.Parse("""
            { "version": 2, "intents": [ { "id": "i1", "description": "x", "rationale": null, "tags": [] } ],
              "edits": [ { "intentId": "i1", "find": "a", "replace": "b", "before": null, "after": null, "comment": "c" } ] }
            """);

        await Assert.That(result.Errors).IsEmpty();
        await Assert.That((await Assert.That(result.Edits).HasSingleItem())).IsEqualTo(new AgentEdit("i1", "a", "b"));
    }

    [Test]
    public void ArgumentValidation() => Assert.ThrowsExactly<ArgumentNullException>(() => AgentEditJson.Parse(null!));

    [Test]
    public async Task TheSchemaIsDraft2020WithADescriptionOnEveryProperty()
    {
        using var schema = JsonDocument.Parse(AgentEditJson.Schema);
        await Assert.That(schema.RootElement.GetProperty("$schema").GetString()).IsEqualTo("https://json-schema.org/draft/2020-12/schema");
        await Assert.That(schema.RootElement.GetProperty("type").GetString()).IsEqualTo("object");

        var properties = 0;
        foreach (var (path, property) in Properties(schema.RootElement, "$"))
        {
            properties++;
            await Assert.That(property.TryGetProperty("description", out var description) && description.GetString()!.Length > 0).IsTrue().Because($"{path} has no description");
        }
        await Assert.That(properties >= 15).IsTrue();
    }

    [Test]
    public async Task SchemaAndParserAgree()
    {
        using var schema = JsonDocument.Parse(AgentEditJson.Schema);
        var documents = SchemaCorpus().ToList();
        await Assert.That(documents.Count >= 50).IsTrue().Because($"only {documents.Count} documents");

        foreach (var (name, document) in documents)
        {
            await Assert.That(MiniSchema.Validate(schema.RootElement, JsonDocument.Parse(document).RootElement, "$") is null).IsTrue().Because($"{name} is not valid under the schema: {MiniSchema.Validate(schema.RootElement, JsonDocument.Parse(document).RootElement, "$")}");
            var result = AgentEditJson.Parse(document);
            await Assert.That(result.Errors.IsEmpty).IsTrue().Because($"{name}: {string.Join("; ", result.Errors)}");
        }
    }

    [Test]
    [Arguments("""{ "intents": [], "edits": [ { "intentId": "i1", "replace": "b" } ] }""")]
    [Arguments("""{ "intents": [], "edits": [ { "intentId": "i1", "find": "", "replace": "b" } ] }""")]
    [Arguments("""{ "intents": [], "edits": [ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": 0 } ] }""")]
    [Arguments("""{ "intents": [], "edits": [ { "intentId": "i1", "find": "a", "replace": "b", "occurrence": "first" } ] }""")]
    [Arguments("""{ "intents": [ { "id": "i1", "description": "x", "cohesion": "loose" } ], "edits": [] }""")]
    [Arguments("""{ "intents": [] }""")]
    public async Task TheSchemaRejectsWhatTheParserReports(string document)
    {
        using var schema = JsonDocument.Parse(AgentEditJson.Schema);

        await Assert.That(MiniSchema.Validate(schema.RootElement, JsonDocument.Parse(document).RootElement, "$")).IsNotNull();
        await Assert.That(AgentEditJson.Parse(document).Errors).IsNotEmpty();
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
            // A keyword this validator doesn't know would be ignored silently: fail instead.
            foreach (var keyword in schema.EnumerateObject())
            {
                if (!Known.Contains(keyword.Name))
                    throw new InvalidOperationException($"The schema uses the keyword {keyword.Name}, which this validator does not check.");
            }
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
