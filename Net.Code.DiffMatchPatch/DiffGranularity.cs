namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The unit in which <see cref="Diff.Compute"/> compares two texts.
/// </summary>
public enum DiffGranularity
{
    /// <summary>Compare character by character, as the original diff-match-patch does. The default.</summary>
    Character,

    /// <summary>Compare word tokens: every diff starts and ends on a word boundary.</summary>
    Word,

    /// <summary>Compare lines: every diff starts and ends on a line boundary.</summary>
    Line,
}
