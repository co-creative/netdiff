using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>How an <see cref="AgentEdit"/> was anchored in the base: the first method of the ladder that found a place.</summary>
[Experimental("DMP0001")]
public enum AnchorMethod
{
    /// <summary><c>Before + Find + After</c> occurs verbatim (ordinal comparison).</summary>
    Exact,

    /// <summary>It occurs when every run of white space, line breaks included, in both texts counts as one space.</summary>
    WhitespaceNormalized,

    /// <summary>Bitap matching found it within <see cref="AnchorOptions.MatchThreshold"/>.</summary>
    Fuzzy,
}
