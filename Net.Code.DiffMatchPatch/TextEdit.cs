namespace Net.Code.DiffMatchPatch;

/// <summary>
/// One edit of a <see cref="ChangeSet"/>: the range of the base text from <paramref name="Start"/> of
/// <paramref name="Length"/> UTF-16 code units is replaced by <paramref name="NewText"/>.
/// An edit with <paramref name="Length"/> 0 is an insertion; one with an empty <paramref name="NewText"/> is a deletion.
/// </summary>
/// <param name="Start">The zero-based offset in the base text where the replaced range starts.</param>
/// <param name="Length">The length of the replaced range.</param>
/// <param name="NewText">The text that replaces the range.</param>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="Start"/> or <paramref name="Length"/> is negative.</exception>
/// <exception cref="ArgumentNullException"><paramref name="NewText"/> is null.</exception>
public readonly record struct TextEdit(int Start, int Length, string NewText)
{
    /// <summary>The zero-based offset in the base text where the replaced range starts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Start { get; init => field = NotNegative(value, nameof(Start)); } = NotNegative(Start, nameof(Start));

    /// <summary>The length of the replaced range; 0 for an insertion.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Length { get; init => field = NotNegative(value, nameof(Length)); } = NotNegative(Length, nameof(Length));

    /// <summary>The text that replaces the range; <c>""</c> for a deletion and for <c>default(TextEdit)</c>.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string NewText { get => field ?? string.Empty; init => field = value ?? throw new ArgumentNullException(nameof(NewText)); }
        = NewText ?? throw new ArgumentNullException(nameof(NewText));

    /// <summary>The offset in the base text just after the replaced range: <see cref="Start"/> plus <see cref="Length"/>.</summary>
    public int End => Start + Length;

    private static int NotNegative(int value, string name)
        => value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Must not be negative.");
}
