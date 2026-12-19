namespace Net.Code.DiffMatchPatch;

/// <summary>The place <see cref="Match.Find"/> found a pattern, with the Bitap score of that place.</summary>
/// <param name="Index">The zero-based offset in the text where the match starts.</param>
/// <param name="Score">
/// The Bitap score of the match: the share of errors in the pattern plus the distance from the expected location divided
/// by the match distance. 0 for an exact match at the expected location; never above the match threshold.
/// </param>
public readonly record struct MatchResult(int Index, double Score);
