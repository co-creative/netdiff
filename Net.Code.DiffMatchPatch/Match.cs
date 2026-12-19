namespace Net.Code.DiffMatchPatch;

/// <summary>
/// Fuzzy search for a pattern near an expected location in a text: the original diff-match-patch's <c>match_main</c>,
/// with the Bitap algorithm.
/// </summary>
public static class Match
{
    /// <summary>
    /// Find the best place of <paramref name="pattern"/> in <paramref name="text"/> near <paramref name="expectedLocation"/>,
    /// allowing errors up to <see cref="MatchSettings.MatchThreshold"/> (the original's <c>match_main</c>).
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="pattern">The pattern to search for; at most 32 characters.</param>
    /// <param name="expectedLocation">
    /// The zero-based offset where the pattern is expected; an offset past the end of the text counts as its end.
    /// </param>
    /// <param name="settings">The match threshold and distance, or <see langword="null"/> for <see cref="MatchSettings.Default"/>.</param>
    /// <returns>The place and score of the best match, or <see langword="null"/> when no place is within the threshold.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="pattern"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="pattern"/> is longer than 32 characters.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="expectedLocation"/> is negative, the threshold is outside [0, 1] or the distance is negative.
    /// </exception>
    public static MatchResult? Find(string text, string pattern, int expectedLocation, MatchSettings? settings = null)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (pattern is null) throw new ArgumentNullException(nameof(pattern));
        if (pattern.Length > Constants.MatchMaxBits)
            throw new ArgumentException($"The pattern must not be longer than {Constants.MatchMaxBits} characters.", nameof(pattern));
        if (expectedLocation < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedLocation), expectedLocation, "Must not be negative.");
        var match = settings ?? MatchSettings.Default;
        Validate(match, nameof(settings));

        var (index, score) = text.FindBestMatch(pattern, expectedLocation, match);
        return index < 0 ? null : new MatchResult(index, score);
    }

    internal static void Validate(MatchSettings settings, string parameterName)
    {
        if (!(settings.MatchThreshold >= 0 && settings.MatchThreshold <= 1))
            throw new ArgumentOutOfRangeException(parameterName, settings.MatchThreshold, $"{nameof(MatchSettings.MatchThreshold)} must be between 0 and 1.");
        if (settings.MatchDistance < 0)
            throw new ArgumentOutOfRangeException(parameterName, settings.MatchDistance, $"{nameof(MatchSettings.MatchDistance)} must not be negative.");
    }
}
