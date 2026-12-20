using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// What the person asked for, as rules <see cref="Proposal.Review"/> checks mechanically: the ranges that may change,
/// the ranges that must not, the patterns whose matches must stay as they are, and the application's own invariants.
/// Two briefs are equal when they hold equal rules in the same order; invariants are compared with their own equality.
/// </summary>
[Experimental("DMP0001")]
public sealed record Brief
{
    /// <summary>A brief with no rules.</summary>
    public static Brief Empty { get; } = new();

    /// <summary>
    /// The ranges of the base that may change; empty (the default) means the whole base. A change outside every range is
    /// reported as <see cref="ViolationKind.OutOfScope"/>; an insertion at a range's start or end is inside it.
    /// </summary>
    public ImmutableArray<TextRange> Scope { get => field.IsDefault ? [] : field; init; }

    /// <summary>
    /// The ranges of the base that must not change. A change that overlaps one, or an insertion strictly inside one, is
    /// reported as <see cref="ViolationKind.Protected"/>.
    /// </summary>
    public ImmutableArray<TextRange> Protect { get => field.IsDefault ? [] : field; init; }

    /// <summary>
    /// The patterns whose matches must stay as they are: a change that alters a match in the base, or produces text a
    /// new match overlaps, is reported as <see cref="ViolationKind.PatternChanged"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The value contains null.</exception>
    public ImmutableArray<PreservePattern> Preserve
    {
        get => field.IsDefault ? [] : field;
        init => field = NoNulls(value, nameof(Preserve));
    }

    /// <summary>The application's own rules, each reported as <see cref="ViolationKind.Invariant"/>.</summary>
    /// <exception cref="ArgumentException">The value contains null.</exception>
    public ImmutableArray<IInvariant> Invariants
    {
        get => field.IsDefault ? [] : field;
        init => field = NoNulls(value, nameof(Invariants));
    }

    /// <summary>Whether the brief has no rules.</summary>
    public bool IsEmpty => Scope.IsEmpty && Protect.IsEmpty && Preserve.IsEmpty && Invariants.IsEmpty;

    /// <summary>Whether <paramref name="other"/> holds equal rules in the same order.</summary>
    /// <param name="other">The brief to compare with.</param>
    public bool Equals(Brief? other)
        => other is not null
            && (ReferenceEquals(this, other)
                || (Scope.SequenceEqual(other.Scope)
                    && Protect.SequenceEqual(other.Protect)
                    && Preserve.SequenceEqual(other.Preserve)
                    && Invariants.SequenceEqual(other.Invariants)));

    /// <summary>A hash code computed from the numbers of rules.</summary>
    public override int GetHashCode() => HashCode.Combine(Scope.Length, Protect.Length, Preserve.Length, Invariants.Length);

    private static ImmutableArray<T> NoNulls<T>(ImmutableArray<T> value, string name) where T : class
        => !value.IsDefault && value.Any(item => item is null) ? throw new ArgumentException("The value contains null.", name) : value;
}

/// <summary>
/// A pattern whose matches must stay as they are (see <see cref="Brief.Preserve"/>): a regular expression with its options
/// and a name for the report. It runs with <see cref="BriefOptions.RegexTimeout"/>.
/// </summary>
/// <param name="Name">The name of the rule, used in the review report.</param>
/// <param name="Pattern">The regular expression.</param>
/// <param name="Options">The options of the regular expression.</param>
/// <exception cref="ArgumentNullException"><paramref name="Name"/> or <paramref name="Pattern"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="Pattern"/> is not a valid regular expression.</exception>
[Experimental("DMP0001")]
public sealed record PreservePattern(string Name, string Pattern, RegexOptions Options = RegexOptions.None)
{
    /// <summary>The name of the rule, used in the review report.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Name { get; init => field = value ?? throw new ArgumentNullException(nameof(Name)); } = Name ?? throw new ArgumentNullException(nameof(Name));

    /// <summary>The regular expression.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is not a valid regular expression.</exception>
    public string Pattern { get; init => field = Validate(value, Options); } = Validate(Pattern, Options);

    internal Regex ToRegex(TimeSpan timeout) => new(Pattern, Options, timeout);

    private static string Validate(string pattern, RegexOptions options)
    {
        if (pattern is null) throw new ArgumentNullException(nameof(Pattern));
        _ = new Regex(pattern, options);
        return pattern;
    }
}

/// <summary>Options for <see cref="Proposal.Review"/>.</summary>
[Experimental("DMP0001")]
public sealed record BriefOptions
{
    /// <summary>
    /// The longest a preserved pattern may take on one text; 1 second by default. A pattern that takes longer is reported
    /// as <see cref="ViolationKind.CheckFailed"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public TimeSpan RegexTimeout
    {
        get;
        init => field = value > TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(RegexTimeout), value, "Must be positive.");
    } = TimeSpan.FromSeconds(1);
}
