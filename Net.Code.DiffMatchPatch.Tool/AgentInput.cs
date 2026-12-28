using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>
/// The intents and edits an agent sent, as the document needs them: line feeds are the document's line endings (add-agent-review-loop,
/// design D9), and the producer is the name the person configured, never the agent's own claim (D13).
/// </summary>
internal sealed record AgentInput(ImmutableArray<Intent> Intents, ImmutableArray<AgentEdit> Edits)
{
    /// <summary>Reads an agent's JSON; a mistake in it is a failure, because an item that is left out cannot be corrected later.</summary>
    /// <exception cref="ToolException">The JSON has errors; the message lists them.</exception>
    public static AgentInput Parse(string json, string documentText, string? producer)
    {
        var parsed = AgentEditJson.Parse(json);
        if (parsed.HasErrors)
        {
            throw new ToolException($"The edits cannot be read; nothing was stored. Correct this and send all of them again:\n{string.Join('\n', parsed.Errors.Select(error => $"  {error}"))}");
        }

        var windows = OnlyCrLf(documentText);
        return new AgentInput(
            [.. parsed.Intents.Select(intent => intent with
            {
                Producer = producer,
                Within = [.. intent.Within.Select(region => region with { Find = Lines(region.Find), Before = OptionalLines(region.Before), After = OptionalLines(region.After) })],
            })],
            [.. parsed.Edits.Select(edit => edit with
            {
                Find = Lines(edit.Find),
                Replace = Lines(edit.Replace),
                Before = OptionalLines(edit.Before),
                After = OptionalLines(edit.After),
            })]);

        string Lines(string text) => windows ? text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal) : text;

        string? OptionalLines(string? text) => text is null ? null : Lines(text);
    }

    /// <summary>The name of <c>--as</c>, checked.</summary>
    public static string? CheckName(string? name)
        => name is not null && string.IsNullOrWhiteSpace(name) ? throw new ToolException("The name of --as is empty.") : name;

    // Whether the text has line endings and every one of them is CRLF.
    private static bool OnlyCrLf(string text)
    {
        var pairs = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                pairs++;
                i++;
            }
            else if (text[i] is '\r' or '\n')
            {
                return false;
            }
        }

        return pairs > 0;
    }
}
