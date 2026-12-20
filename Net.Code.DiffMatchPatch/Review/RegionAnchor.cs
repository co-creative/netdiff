using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// A region of the base an <see cref="Intent"/> claims to touch, as an agent identifies it: the text
/// <paramref name="Find"/>, with optional <see cref="Before"/> and <see cref="After"/> context and an
/// <see cref="Occurrence"/>. It is anchored in the base by the same ladder as an <see cref="AgentEdit"/>; the claimed
/// region is the range of <paramref name="Find"/>.
/// </summary>
/// <param name="Find">The text of the region; not empty.</param>
/// <exception cref="ArgumentNullException"><paramref name="Find"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="Find"/> is empty.</exception>
[Experimental("DMP0001")]
public sealed record RegionAnchor(string Find)
{
    /// <summary>The text of the region; not empty.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string Find { get; init => field = NotEmpty(value); } = NotEmpty(Find);

    /// <summary>Text that must end immediately before <see cref="Find"/>, or <see langword="null"/>.</summary>
    public string? Before { get; init; }

    /// <summary>Text that must start immediately after <see cref="Find"/>, or <see langword="null"/>.</summary>
    public string? After { get; init; }

    /// <summary>Which of the places that match the region it claims; <see cref="Occurrence.One"/> by default.</summary>
    public Occurrence Occurrence { get; init; }

    /// <summary>The region as an edit that changes nothing, for the anchorer.</summary>
    internal AgentEdit ToEdit(string intentId) => new(intentId, Find, Find) { Before = Before, After = After, Occurrence = Occurrence };

    private static string NotEmpty(string value)
        => value switch
        {
            null => throw new ArgumentNullException(nameof(Find)),
            { Length: 0 } => throw new ArgumentException("The text of a region must not be empty.", nameof(Find)),
            _ => value,
        };
}
