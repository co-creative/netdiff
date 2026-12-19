using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>How <see cref="Proposal.Render"/> treats pending changes.</summary>
[Experimental("DMP0001")]
public enum PendingPolicy
{
    /// <summary>Pending changes render as the base text: the result is what the decisions so far give.</summary>
    AsBase,

    /// <summary>
    /// Pending changes render as proposed, except changes of a choice group in which nothing is chosen: the result is
    /// what accepting every undecided change would give.
    /// </summary>
    AsProposed,
}
