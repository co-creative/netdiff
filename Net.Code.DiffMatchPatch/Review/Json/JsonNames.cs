using System.Globalization;

namespace Net.Code.DiffMatchPatch.Review.Json;

/// <summary>The camelCase names the JSON formats use for enum values, without reflection.</summary>
internal static class JsonNames
{
    public static readonly string[] ChangeStates = ["pending", "accepted", "modified", "rejected", "superseded", "stale", "alreadyApplied"];
    public static readonly string[] Cohesions = ["atomic", "divisible"];
    public static readonly string[] Associations = ["before", "after"];
    public static readonly string[] Granularities = ["character", "word", "line"];
    public static readonly string[] AnchorMethods = ["exact", "whitespaceNormalized", "fuzzy"];
    public static readonly string[] UnanchoredReasons = ["notFound", "ambiguous", "occurrenceOutOfRange", "overlaps", "unknownIntent"];
    public static readonly string[] UnrealisedClaimReasons = ["notInTarget", "notAnchored"];

    public static readonly (string Name, RegexOptions Value)[] RegexFlags =
    [
        ("ignoreCase", RegexOptions.IgnoreCase),
        ("multiline", RegexOptions.Multiline),
        ("explicitCapture", RegexOptions.ExplicitCapture),
        ("compiled", RegexOptions.Compiled),
        ("singleline", RegexOptions.Singleline),
        ("ignorePatternWhitespace", RegexOptions.IgnorePatternWhitespace),
        ("rightToLeft", RegexOptions.RightToLeft),
        ("ecmaScript", RegexOptions.ECMAScript),
        ("cultureInvariant", RegexOptions.CultureInvariant),
        ("nonBacktracking", (RegexOptions)1024),
    ];

    public static string Name<T>(string[] names, T value) where T : struct, Enum => names[Convert.ToInt32(value, CultureInfo.InvariantCulture)];

    public static bool TryParse<T>(string[] names, string? name, out T value) where T : struct, Enum
    {
        var index = name is null ? -1 : Array.FindIndex(names, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        value = index < 0 ? default : (T)(object)index;
        return index >= 0;
    }

    public static string Occurrence(Occurrence occurrence) => occurrence.ToString();

    /// <summary>"one", "all" or a positive number, in any letter case; a number may be given as a string.</summary>
    public static bool TryParseOccurrence(string? text, out Occurrence occurrence)
    {
        occurrence = Review.Occurrence.One;
        if (text is null || string.Equals(text, "one", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(text, "all", StringComparison.OrdinalIgnoreCase))
        {
            occurrence = Review.Occurrence.All;
            return true;
        }
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1)
        {
            occurrence = Review.Occurrence.Nth(n);
            return true;
        }
        return false;
    }
}
