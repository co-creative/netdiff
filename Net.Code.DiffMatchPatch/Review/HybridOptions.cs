using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Options for <see cref="Proposal.FromText(string, string, IEnumerable{Intent}, IEnumerable{AgentEdit}, HybridOptions?, ProposalOptions?)"/>.
/// </summary>
[Experimental("DMP0001")]
public sealed record HybridOptions
{
    /// <summary>
    /// The granularity of the diff between the base and the target; <see cref="DiffGranularity.Word"/> by default,
    /// because word changes are what claims describe.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public DiffGranularity Granularity
    {
        get;
        init => field = value is DiffGranularity.Character or DiffGranularity.Word or DiffGranularity.Line
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Granularity), value, "Unknown granularity.");
    } = DiffGranularity.Word;

    /// <summary>The cleanup of the diff; <see cref="DiffCleanup.None"/> by default, the minimal diff.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public DiffCleanup Cleanup
    {
        get;
        init => field = value is DiffCleanup.None or DiffCleanup.Semantic or DiffCleanup.Efficiency
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Cleanup), value, "Unknown cleanup.");
    }

    /// <summary>
    /// Whether neighbouring changes are joined where little text between them stays the same, so that a rewritten phrase
    /// is one change and not a change for each word; <see langword="true"/> by default. Two changes are joined when they
    /// belong to the same intent, or both to none, and the text between them has no line break and at most as many word
    /// tokens as the longer of the old and new text of each of them. Only at <see cref="DiffGranularity.Word"/>.
    /// </summary>
    public bool JoinChanges { get; init; } = true;

    /// <summary>The options the claims are anchored with in the base; the defaults of <see cref="AnchorOptions"/> by default.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public AnchorOptions Anchoring { get; init => field = value ?? throw new ArgumentNullException(nameof(Anchoring)); } = new();
}
