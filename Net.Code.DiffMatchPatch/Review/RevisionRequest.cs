using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// A reviewer's request for a better version of a change or of an intent (<see cref="Proposal.RequestRevision"/>). It is
/// about the change, or about the changes of the intent that are not decided yet; they stay as they are until the agent
/// answers (<see cref="Proposal.Revise"/>) or the reviewer decides on them.
/// Two requests are equal when their members are equal.
/// </summary>
[Experimental("DMP0001")]
public sealed record RevisionRequest
{
    internal RevisionRequest(string? intentId, string? changeId, string comment, DecisionMetadata? metadata)
    {
        IntentId = intentId;
        ChangeId = changeId;
        Comment = comment;
        Metadata = metadata;
    }

    /// <summary>The id of the intent the request is about, or <see langword="null"/> when it is about one change.</summary>
    public string? IntentId { get; internal init; }

    /// <summary>The id of the change the request is about, or <see langword="null"/> when it is about an intent.</summary>
    public string? ChangeId { get; internal init; }

    /// <summary>The id of the intent or the change the request is about.</summary>
    public string TargetId => (IntentId ?? ChangeId)!;

    /// <summary>What the reviewer asks, in words for the agent.</summary>
    public string Comment { get; }

    /// <summary>What the application recorded with the request, or <see langword="null"/>.</summary>
    public DecisionMetadata? Metadata { get; }

    internal bool HasTarget(RevisionRequest other) => IntentId == other.IntentId && ChangeId == other.ChangeId;
}
