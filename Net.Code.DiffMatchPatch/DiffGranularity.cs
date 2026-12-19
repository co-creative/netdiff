namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The unit in which <see cref="Diff.Compute"/> compares two texts.
/// </summary>
/// <remarks>
/// Word and line diffs encode each distinct token as one character. Past 43,690 distinct tokens in the first text,
/// or 65,535 in both, the rest of the text is one token; the result stays valid but is coarser there.
/// </remarks>
public enum DiffGranularity
{
    /// <summary>Compare character by character, as the original diff-match-patch does. The default.</summary>
    Character,

    /// <summary>
    /// Compare word tokens: every diff starts and ends on a token boundary. A token is a run of letters, marks,
    /// numbers and connector punctuation; a single ideograph or kana; a line break (<c>\r\n</c>, <c>\n</c> or
    /// <c>\r</c>); a run of other white space; or any other single code point, such as a punctuation mark.
    /// </summary>
    Word,

    /// <summary>
    /// Compare lines: every diff starts and ends on a line boundary. A line runs up to and including a line feed;
    /// a carriage return is part of its line, so a changed line ending is a changed line.
    /// </summary>
    Line,
}
