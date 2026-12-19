using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>Why an <see cref="AgentEdit"/> did not anchor.</summary>
[Experimental("DMP0001")]
public enum UnanchoredReason
{
    /// <summary>No place matches at any enabled method; the candidates are the closest places fuzzy matching found.</summary>
    NotFound,

    /// <summary>The occurrence is <see cref="Occurrence.One"/> and more than one place matches; the candidates are those places.</summary>
    Ambiguous,

    /// <summary>The occurrence is <see cref="Occurrence.Nth(int)"/> and there are fewer places; the candidates are those places.</summary>
    OccurrenceOutOfRange,

    /// <summary>
    /// The edit anchors where an earlier anchored change already is, without a common choice key; the candidate is that
    /// place and <see cref="UnanchoredEdit.OverlapsChangeId"/> names the other change.
    /// </summary>
    Overlaps,

    /// <summary>The edit's intent id names no intent of the proposal.</summary>
    UnknownIntent,
}
