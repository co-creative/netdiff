using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// What <see cref="AgentEditJson.Parse"/> read from an agent's document: the valid intents and edits, and an error for
/// every item it skipped. Two results are equal when they list equal intents, edits and errors in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record AgentEditParseResult
{
    internal AgentEditParseResult(ImmutableArray<Intent> intents, ImmutableArray<AgentEdit> edits, ImmutableArray<AgentEditParseError> errors)
    {
        Intents = intents;
        Edits = edits;
        Errors = errors;
    }

    /// <summary>The valid intents, in document order.</summary>
    public ImmutableArray<Intent> Intents { get; }

    /// <summary>The valid edits, in document order.</summary>
    public ImmutableArray<AgentEdit> Edits { get; }

    /// <summary>The problems found, in document order: one for each skipped item, or one for a document that could not be read.</summary>
    public ImmutableArray<AgentEditParseError> Errors { get; }

    /// <summary>Whether there are <see cref="Errors"/>.</summary>
    public bool HasErrors => !Errors.IsEmpty;

    /// <summary>Whether <paramref name="other"/> lists equal intents, edits and errors.</summary>
    /// <param name="other">The result to compare with.</param>
    public bool Equals(AgentEditParseResult? other)
        => other is not null && Intents.SequenceEqual(other.Intents) && Edits.SequenceEqual(other.Edits) && Errors.SequenceEqual(other.Errors);

    /// <summary>A hash code computed from the numbers of intents, edits and errors.</summary>
    public override int GetHashCode() => HashCode.Combine(Intents.Length, Edits.Length, Errors.Length);
}

/// <summary>A problem in an agent's document: where it is and what is wrong.</summary>
/// <param name="Path">The JSON path of the item or value, such as <c>$.edits[1]</c> or <c>$.edits[1].occurrence</c>; <c>$</c> for the whole document.</param>
/// <param name="Message">What is wrong, in words an agent can act on.</param>
[Experimental("DMP0001")]
public sealed record AgentEditParseError(string Path, string Message)
{
    /// <summary>The path and the message, as <c>"$.edits[1]: ..."</c>.</summary>
    public override string ToString() => Path + ": " + Message;
}
