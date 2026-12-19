using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>Options for creating a <see cref="Proposal"/>.</summary>
[Experimental("DMP0001")]
public sealed record ProposalOptions
{
    /// <summary>
    /// The id of the proposal, or <see langword="null"/> (the default) for a new <see cref="Guid"/> in <c>"N"</c> format.
    /// </summary>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string? Id
    {
        get;
        init => field = value is { Length: 0 } ? throw new ArgumentException("The proposal id must not be empty.", nameof(Id)) : value;
    }
}
