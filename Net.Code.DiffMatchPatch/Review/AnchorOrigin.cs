using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Where a <see cref="ProposedChange"/> came from: the <see cref="AgentEdit"/> it was anchored from, how and where.
/// The change itself is narrowed to the part that differs (<see cref="AnchorOptions.Granularity"/>); the matched range is the whole of <c>Before + Find + After</c>.
/// </summary>
/// <param name="Edit">The edit, with its id.</param>
/// <param name="Method">The method that anchored it.</param>
/// <param name="Score">The share of errors of a <see cref="AnchorMethod.Fuzzy"/> place, from 0 to 1; 0 for the other methods.</param>
/// <param name="MatchStart">The zero-based offset in the base where the matched text starts.</param>
/// <param name="MatchLength">The length of the matched text.</param>
/// <param name="Occurrence">The 1-based number of the place among the places the method found, in base order.</param>
/// <exception cref="ArgumentNullException"><paramref name="Edit"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="Edit"/> has no id.</exception>
/// <exception cref="ArgumentOutOfRangeException">
/// <paramref name="Method"/> is not defined, <paramref name="Score"/> is outside [0, 1], <paramref name="MatchStart"/> or
/// <paramref name="MatchLength"/> is negative, or <paramref name="Occurrence"/> is less than 1.
/// </exception>
[Experimental("DMP0001")]
public sealed record AnchorOrigin(AgentEdit Edit, AnchorMethod Method, double Score, int MatchStart, int MatchLength, int Occurrence)
{
    /// <summary>The edit, with its id.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The edit has no id.</exception>
    public AgentEdit Edit { get; init => field = WithId(value); } = WithId(Edit);

    /// <summary>The method that anchored the edit.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public AnchorMethod Method
    {
        get;
        init => field = value is AnchorMethod.Exact or AnchorMethod.WhitespaceNormalized or AnchorMethod.Fuzzy ? value : throw new ArgumentOutOfRangeException(nameof(Method), value, "Unknown method.");
    } = Method is AnchorMethod.Exact or AnchorMethod.WhitespaceNormalized or AnchorMethod.Fuzzy ? Method : throw new ArgumentOutOfRangeException(nameof(Method), Method, "Unknown method.");

    /// <summary>The share of errors of a <see cref="AnchorMethod.Fuzzy"/> place, from 0 to 1; 0 for the other methods.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside [0, 1].</exception>
    public double Score
    {
        get;
        init => field = value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(Score), value, "Must be between 0 and 1.");
    } = Score is >= 0 and <= 1 ? Score : throw new ArgumentOutOfRangeException(nameof(Score), Score, "Must be between 0 and 1.");

    /// <summary>The zero-based offset in the base where the matched text starts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MatchStart { get; init => field = NotNegative(value, nameof(MatchStart)); } = NotNegative(MatchStart, nameof(MatchStart));

    /// <summary>The length of the matched text.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MatchLength { get; init => field = NotNegative(value, nameof(MatchLength)); } = NotNegative(MatchLength, nameof(MatchLength));

    /// <summary>The 1-based number of the place among the places the method found, in base order.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int Occurrence
    {
        get;
        init => field = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(Occurrence), value, "Must be at least 1.");
    } = Occurrence >= 1 ? Occurrence : throw new ArgumentOutOfRangeException(nameof(Occurrence), Occurrence, "Must be at least 1.");

    /// <summary>The id of the edit.</summary>
    public string EditId => Edit.Id!;

    private static AgentEdit WithId(AgentEdit edit)
        => edit is null ? throw new ArgumentNullException(nameof(Edit))
            : edit.Id is null ? throw new ArgumentException("The edit must have an id.", nameof(Edit))
            : edit;

    private static int NotNegative(int value, string name)
        => value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Must not be negative.");
}
