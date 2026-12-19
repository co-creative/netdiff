namespace Net.Code.DiffMatchPatch;

/// <summary>
/// How closely and how near its expected location <see cref="PatchList.Apply"/> and <see cref="Match.Find"/> must find a pattern
/// (the original's <c>Match_Threshold</c> and <c>Match_Distance</c>). <see cref="PatchList.Apply"/> and <see cref="Match.Find"/> validate the values.
/// </summary>
/// <param name="MatchThreshold">At what point no match is declared, from 0 (only a perfect match) to 1 (very loose).</param>
/// <param name="MatchDistance">
/// How far to search for a match (0 = exact location, 1000+ = broad match).
/// A match this many characters away from the expected location adds
/// 1.0 to the score (0.0 is a perfect match). Must not be negative.
/// </param>
public readonly record struct MatchSettings(float MatchThreshold, int MatchDistance)
{
    /// <summary>The original's defaults: a threshold of 0.5 and a distance of 1000.</summary>
    public static MatchSettings Default { get; } = new MatchSettings(0.5f, 1000);
}
