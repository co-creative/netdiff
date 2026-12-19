using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>The kind of an <see cref="Occurrence"/>.</summary>
[Experimental("DMP0001")]
public enum OccurrenceKind
{
    /// <summary>The edit must identify exactly one place.</summary>
    One,

    /// <summary>The edit applies to every place.</summary>
    All,

    /// <summary>The edit applies to the n-th place, in base order.</summary>
    Nth,
}

/// <summary>
/// Which of the places that match an <see cref="AgentEdit"/> it applies to: <see cref="One"/> (the default),
/// <see cref="All"/> or <see cref="Nth(int)"/>.
/// </summary>
[Experimental("DMP0001")]
public readonly record struct Occurrence
{
    private Occurrence(OccurrenceKind kind, int n)
    {
        Kind = kind;
        N = n;
    }

    /// <summary>The edit must identify exactly one place; the default value.</summary>
    public static Occurrence One => default;

    /// <summary>The edit applies to every place.</summary>
    public static Occurrence All => new(OccurrenceKind.All, 0);

    /// <summary>The kind of occurrence.</summary>
    public OccurrenceKind Kind { get; }

    /// <summary>For <see cref="OccurrenceKind.Nth"/>, the 1-based number of the place; otherwise 0.</summary>
    public int N { get; }

    /// <summary>The edit applies to the <paramref name="n"/>-th place, in base order.</summary>
    /// <param name="n">The 1-based number of the place.</param>
    /// <returns>The occurrence.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/> is less than 1.</exception>
    public static Occurrence Nth(int n)
        => n >= 1 ? new(OccurrenceKind.Nth, n) : throw new ArgumentOutOfRangeException(nameof(n), n, "Must be at least 1.");

    /// <summary>The occurrence as agents write it: <c>"one"</c>, <c>"all"</c> or the number of the place.</summary>
    public override string ToString()
        => Kind switch
        {
            OccurrenceKind.All => "all",
            OccurrenceKind.Nth => N.ToString(CultureInfo.InvariantCulture),
            _ => "one",
        };
}
