using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>A range of a text: <paramref name="Length"/> UTF-16 code units from <paramref name="Start"/>.</summary>
/// <param name="Start">The zero-based offset where the range starts.</param>
/// <param name="Length">The length of the range; 0 for a position.</param>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="Start"/> or <paramref name="Length"/> is negative.</exception>
[Experimental("DMP0001")]
public readonly record struct TextRange(int Start, int Length)
{
    /// <summary>The zero-based offset where the range starts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Start { get; init => field = NotNegative(value, nameof(Start)); } = NotNegative(Start, nameof(Start));

    /// <summary>The length of the range; 0 for a position.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Length { get; init => field = NotNegative(value, nameof(Length)); } = NotNegative(Length, nameof(Length));

    /// <summary>The offset just after the range: <see cref="Start"/> plus <see cref="Length"/>.</summary>
    public int End => Start + Length;

    /// <summary>Whether a change of <paramref name="length"/> from <paramref name="start"/> lies inside the range; an insertion at its start or end counts as inside.</summary>
    internal bool Contains(int start, int length) => start >= Start && start + length <= End;

    private static int NotNegative(int value, string name)
        => value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Must not be negative.");
}
