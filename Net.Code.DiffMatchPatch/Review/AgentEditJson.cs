using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

using Net.Code.DiffMatchPatch.Review.Json;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Reads the edits an agent writes, <c>{ "intents": [...], "edits": [...] }</c> or a bare array of edits, and gives the
/// JSON Schema of that document for the input schema of an LLM tool. Reading is lenient: a mistake of the agent never
/// throws, it skips the item and reports where it is, so that one malformed edit does not lose the others.
/// </summary>
[Experimental("DMP0001")]
public static class AgentEditJson
{
    /// <summary>
    /// Read an agent's document. Each intent and edit that is not valid is skipped with an error that gives its JSON path
    /// and what is wrong; the other items are read. Properties the format does not know are ignored, and an optional
    /// property may be <c>null</c>. A document that is not JSON, or not an object or array, gives one error with the
    /// path <c>$</c>. An intent without <c>description</c> gets an empty one. <c>occurrence</c> is <c>"one"</c> (the
    /// default), <c>"all"</c> or a positive integer n meaning <see cref="Occurrence.Nth"/>(n), also as a string and in any
    /// letter case. Whether the intent ids of the edits exist is left to <see cref="Proposal.FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/>,
    /// which reports them as <see cref="UnanchoredReason.UnknownIntent"/>.
    /// </summary>
    /// <param name="json">The agent's output.</param>
    /// <returns>The intents and edits read, and the errors.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    public static AgentEditParseResult Parse(string json)
    {
        if (json is null) throw new ArgumentNullException(nameof(json));
        var intents = ImmutableArray.CreateBuilder<Intent>();
        var edits = ImmutableArray.CreateBuilder<AgentEdit>();
        var errors = ImmutableArray.CreateBuilder<AgentEditParseError>();

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException e)
        {
            errors.Add(new AgentEditParseError("$", "The answer is not JSON: " + e.Message + " Send only the JSON document, without prose or code fences."));
            return Result();
        }

        using (document)
        {
            var root = document.RootElement;
            switch (root.ValueKind)
            {
                case JsonValueKind.Array:
                    ReadItems(root, "$", ReadEdit, edits, errors);
                    break;
                case JsonValueKind.Object:
                    if (root.TryGetProperty("intents", out var intentArray) && intentArray.ValueKind != JsonValueKind.Null)
                    {
                        if (intentArray.ValueKind == JsonValueKind.Array) ReadItems(intentArray, "$.intents", ReadIntent, intents, errors);
                        else errors.Add(new AgentEditParseError("$.intents", "\"intents\" must be an array of intents."));
                    }
                    if (root.TryGetProperty("edits", out var editArray) && editArray.ValueKind == JsonValueKind.Array)
                        ReadItems(editArray, "$.edits", ReadEdit, edits, errors);
                    else
                        errors.Add(new AgentEditParseError("$.edits", "\"edits\" must be an array of edits."));
                    break;
                default:
                    errors.Add(new AgentEditParseError("$", "The document must be an object with \"intents\" and \"edits\", or an array of edits."));
                    break;
            }
        }
        return Result();

        AgentEditParseResult Result() => new(intents.ToImmutable(), edits.ToImmutable(), errors.ToImmutable());
    }

    /// <summary>
    /// The JSON Schema (draft 2020-12) of the document <see cref="Parse"/> reads, in its object form, with a description on
    /// every property: usable as the input schema of an LLM tool definition. Every document valid under it parses without
    /// errors.
    /// </summary>
    public static string Schema => SchemaText;

    private static void ReadItems<T>(JsonElement array, string path, Func<JsonElement, string, T> read, ImmutableArray<T>.Builder items, ImmutableArray<AgentEditParseError>.Builder errors)
    {
        var i = 0;
        foreach (var element in array.EnumerateArray())
        {
            var itemPath = $"{path}[{i++}]";
            try
            {
                items.Add(read(element, itemPath));
            }
            catch (ItemException e)
            {
                errors.Add(new AgentEditParseError(e.Path, e.Message));
            }
        }
    }

    private static Intent ReadIntent(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object) throw new ItemException(path, "An intent must be an object.");
        var cohesion = Cohesion.Atomic;
        if (OptionalString(element, "cohesion", path) is { } cohesionName && !JsonNames.TryParse(JsonNames.Cohesions, cohesionName, out cohesion))
            throw new ItemException(path + ".cohesion", $"Unknown cohesion \"{cohesionName}\"; use \"atomic\" or \"divisible\".");
        var requires = ImmutableArray<string>.Empty;
        if (Optional(element, "requires") is { } requiresElement)
        {
            if (requiresElement.ValueKind != JsonValueKind.Array || requiresElement.EnumerateArray().Any(r => r.ValueKind != JsonValueKind.String))
                throw new ItemException(path + ".requires", "\"requires\" must be an array of intent ids.");
            requires = requiresElement.EnumerateArray().Select(r => r.GetString()!).ToImmutableArray();
        }
        var within = ImmutableArray<RegionAnchor>.Empty;
        if (Optional(element, "within") is { } withinElement)
        {
            if (withinElement.ValueKind != JsonValueKind.Array)
                throw new ItemException(path + ".within", "\"within\" must be an array of regions.");
            within = withinElement.EnumerateArray().Select((region, j) => ReadRegion(region, $"{path}.within[{j}]")).ToImmutableArray();
        }
        return Create(path, () => new Intent(RequiredString(element, "id", path, "the id of the intent"), OptionalString(element, "description", path) ?? "")
        {
            Rationale = OptionalString(element, "rationale", path),
            Cohesion = cohesion,
            Requires = requires,
            Producer = OptionalString(element, "producer", path),
            Within = within,
        });
    }

    private static RegionAnchor ReadRegion(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object) throw new ItemException(path, "A region must be an object.");
        return Create(path, () => new RegionAnchor(RequiredString(element, "find", path, "the non-empty text of the region"))
        {
            Before = OptionalString(element, "before", path),
            After = OptionalString(element, "after", path),
            Occurrence = ReadOccurrence(element, path),
        });
    }

    private static AgentEdit ReadEdit(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object) throw new ItemException(path, "An edit must be an object.");
        return Create(path, () => new AgentEdit(
            RequiredString(element, "intentId", path, "the id of the intent the edit serves"),
            RequiredString(element, "find", path, "the non-empty text to replace"),
            RequiredString(element, "replace", path, "the replacement text, empty to delete"))
        {
            Id = OptionalString(element, "id", path),
            Before = OptionalString(element, "before", path),
            After = OptionalString(element, "after", path),
            Occurrence = ReadOccurrence(element, path),
            ChoiceKey = OptionalString(element, "choiceKey", path),
        });
    }

    private static Occurrence ReadOccurrence(JsonElement element, string path)
    {
        var value = Optional(element, "occurrence");
        var text = value?.ValueKind switch
        {
            null => null,
            JsonValueKind.String => value.Value.GetString(),
            JsonValueKind.Number when value.Value.TryGetInt32(out var n) => n.ToString(CultureInfo.InvariantCulture),
            _ => "?",
        };
        return JsonNames.TryParseOccurrence(text, out var occurrence)
            ? occurrence
            : throw new ItemException(path + ".occurrence", $"Unknown occurrence {value!.Value.GetRawText()}; use \"one\", \"all\" or a positive integer n for the n-th place.");
    }

    /// <summary>The property, or null when it is missing or null.</summary>
    private static JsonElement? Optional(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

    private static string? OptionalString(JsonElement element, string name, string path)
        => Optional(element, name) is not { } value ? null
            : value.ValueKind == JsonValueKind.String ? value.GetString()
            : throw new ItemException($"{path}.{name}", $"\"{name}\" must be a string.");

    private static string RequiredString(JsonElement element, string name, string path, string what)
        => OptionalString(element, name, path) ?? throw new ItemException(path, $"\"{name}\" is missing; it must be {what}.");

    /// <summary>Create an item, turning the validation of its constructor into an error at the property it names.</summary>
    private static T Create<T>(string path, Func<T> create)
    {
        try
        {
            return create();
        }
        catch (ArgumentException e)
        {
            var property = e.ParamName is { Length: > 0 } name ? "." + char.ToLowerInvariant(name[0]) + name.Substring(1) : "";
            var message = e.ParamName is null ? e.Message : e.Message.Replace($" (Parameter '{e.ParamName}')", "");
            throw new ItemException(path + property, message);
        }
    }

    private sealed class ItemException(string path, string message) : Exception(message)
    {
        public string Path { get; } = path;
    }

    private const string SchemaText = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "Agent edits",
          "description": "Proposed changes to a text, grouped by intent. Each edit replaces the text 'find' with 'replace'; there are no line numbers or offsets. The changes are reviewed before they are applied.",
          "type": "object",
          "properties": {
            "intents": {
              "description": "Why the text changes: one intent per goal, which the edits that serve it name by id.",
              "type": "array",
              "items": { "$ref": "#/$defs/intent" }
            },
            "edits": {
              "description": "The edits, in any order. Edits must not overlap unless they are alternatives with the same choiceKey.",
              "type": "array",
              "items": { "$ref": "#/$defs/edit" }
            }
          },
          "required": ["intents", "edits"],
          "additionalProperties": false,
          "$defs": {
            "occurrence": {
              "description": "Which place to change when before + find + after occurs more than once: \"one\" (default; it must occur exactly once), \"all\" (every place), or a positive integer n (the n-th place, counted from 1).",
              "oneOf": [
                { "type": "string", "enum": ["one", "all"] },
                { "type": "integer", "minimum": 1 }
              ]
            },
            "intent": {
              "type": "object",
              "properties": {
                "id": { "description": "A short id that edits refer to, such as \"i1\".", "type": "string", "minLength": 1 },
                "description": { "description": "What the intent achieves, in one sentence a reviewer reads.", "type": "string" },
                "rationale": { "description": "Why it is needed, for the reviewer.", "type": "string" },
                "cohesion": {
                  "description": "\"atomic\" (default) when the reviewer should accept or reject all its edits together, \"divisible\" when each edit can be decided on its own.",
                  "type": "string",
                  "enum": ["atomic", "divisible"]
                },
                "requires": {
                  "description": "The ids of intents this one depends on.",
                  "type": "array",
                  "items": { "type": "string", "minLength": 1 }
                },
                "producer": { "description": "Who proposed the intent, such as the agent's name.", "type": "string" },
                "within": {
                  "description": "The regions of the text this intent may change, found like edits; a change outside them is flagged for the reviewer.",
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "find": { "description": "The text of the region, copied exactly.", "type": "string", "minLength": 1 },
                      "before": { "description": "Text immediately before the region, to tell it apart from other places.", "type": "string" },
                      "after": { "description": "Text immediately after the region, to tell it apart from other places.", "type": "string" },
                      "occurrence": { "description": "Which place to change when before + find + after occurs more than once: \"one\" (default), \"all\" or a positive integer n.", "$ref": "#/$defs/occurrence" }
                    },
                    "required": ["find"],
                    "additionalProperties": false
                  }
                }
              },
              "required": ["id", "description"],
              "additionalProperties": false
            },
            "edit": {
              "type": "object",
              "properties": {
                "id": { "description": "An optional id, used to send a corrected edit again; ids e1, e2, ... are given otherwise.", "type": "string", "minLength": 1 },
                "intentId": { "description": "The id of the intent this edit serves.", "type": "string", "minLength": 1 },
                "find": { "description": "The text to replace, copied exactly from the document, white space included. Not empty.", "type": "string", "minLength": 1 },
                "replace": { "description": "The replacement text; empty to delete.", "type": "string" },
                "before": { "description": "Optional text that immediately precedes 'find' in the document, to pick the right place. It is not changed.", "type": "string" },
                "after": { "description": "Optional text that immediately follows 'find' in the document, to pick the right place. It is not changed.", "type": "string" },
                "occurrence": { "description": "Which place to change when before + find + after occurs more than once: \"one\" (default), \"all\" or a positive integer n.", "$ref": "#/$defs/occurrence" },
                "choiceKey": { "description": "Edits with the same choiceKey are alternatives: the reviewer chooses at most one.", "type": "string", "minLength": 1 }
              },
              "required": ["intentId", "find", "replace"],
              "additionalProperties": false
            }
          }
        }
        """;
}
