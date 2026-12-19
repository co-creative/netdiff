namespace Net.Code.DiffMatchPatch.Review;

/// <summary>Validation of the ids of the review types.</summary>
internal static class Ids
{
    public static string Required(string value, string name)
        => value switch
        {
            null => throw new ArgumentNullException(name),
            { Length: 0 } => throw new ArgumentException("An id must not be empty.", name),
            _ => value,
        };

    public static string? Optional(string? value, string name)
        => value is { Length: 0 } ? throw new ArgumentException("An id must not be empty; use null for none.", name) : value;
}
