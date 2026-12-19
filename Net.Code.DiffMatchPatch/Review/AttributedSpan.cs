using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>A span of an <see cref="AttributedText"/>: <paramref name="Length"/> UTF-16 code units from <paramref name="Start"/>, and where they came from.</summary>
/// <param name="Start">The zero-based offset in the text where the span starts.</param>
/// <param name="Length">The length of the span; positive.</param>
/// <param name="Origin">Where the span's text came from.</param>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="Start"/> is negative or <paramref name="Length"/> is not positive.</exception>
/// <exception cref="ArgumentNullException"><paramref name="Origin"/> is null.</exception>
[Experimental("DMP0001")]
public readonly record struct AttributedSpan(int Start, int Length, SpanOrigin Origin)
{
    /// <summary>The zero-based offset in the text where the span starts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Start { get; init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(Start), value, "Must not be negative."); }
        = Start >= 0 ? Start : throw new ArgumentOutOfRangeException(nameof(Start), Start, "Must not be negative.");

    /// <summary>The length of the span; positive.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int Length { get; init => field = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(Length), value, "Must be positive."); }
        = Length > 0 ? Length : throw new ArgumentOutOfRangeException(nameof(Length), Length, "Must be positive.");

    /// <summary>Where the span's text came from.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public SpanOrigin Origin { get; init => field = value ?? throw new ArgumentNullException(nameof(Origin)); }
        = Origin ?? throw new ArgumentNullException(nameof(Origin));
}
