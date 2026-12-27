using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>Options for anchoring <see cref="AgentEdit"/>s in a base.</summary>
[Experimental("DMP0001")]
public sealed record AnchorOptions
{
    /// <summary>
    /// Whether an edit that does not occur verbatim may anchor where it occurs when every run of white space counts as one
    /// space; <see langword="true"/> by default.
    /// </summary>
    public bool AllowWhitespaceNormalization { get; init; } = true;

    /// <summary>
    /// Whether an edit that does not occur verbatim or white-space-normalised may anchor at the best fuzzy place;
    /// <see langword="false"/> by default, because a fuzzy place is a guess.
    /// </summary>
    public bool AllowFuzzy { get; init; }

    /// <summary>
    /// The highest share of errors a fuzzy place may have, from 0 to 1; 0.5 by default. It also bounds the candidates of
    /// an edit that is not found.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside [0, 1].</exception>
    public double MatchThreshold
    {
        get;
        init => field = value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(MatchThreshold), value, "Must be between 0 and 1.");
    } = 0.5;

    /// <summary>
    /// What a change keeps of an edit: the part of <see cref="AgentEdit.Find"/> that differs from
    /// <see cref="AgentEdit.Replace"/>, in whole words by default (<see cref="DiffGranularity.Word"/>), so that a reviewer
    /// rewrites words and not parts of them; or in characters or whole lines. A change never reaches outside
    /// <see cref="AgentEdit.Find"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public DiffGranularity Granularity
    {
        get;
        init => field = value is DiffGranularity.Character or DiffGranularity.Word or DiffGranularity.Line
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Granularity), value, "Unknown granularity.");
    } = DiffGranularity.Word;

    /// <summary>The most candidates listed for an edit that does not anchor; 5 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MaxCandidates
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(MaxCandidates), value, "Must not be negative.");
    } = 5;
}
