namespace Net.Code.DiffMatchPatch;

/// <summary>
/// One operation of a diff: a piece of text that is equal in both texts, deleted from the first or inserted into the second.
/// </summary>
/// <param name="Operation">Whether the text is equal, deleted or inserted.</param>
/// <param name="Text">The text.</param>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="Operation"/> is not a defined <see cref="DiffMatchPatch.Operation"/>.</exception>
/// <exception cref="ArgumentNullException"><paramref name="Text"/> is null.</exception>
public readonly record struct Diff(Operation Operation, string Text)
{
    /// <summary>Whether the text is equal in both texts, deleted from the first or inserted into the second.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="DiffMatchPatch.Operation"/>.</exception>
    public Operation Operation { get; init => field = ValidateOperation(value); } = ValidateOperation(Operation);

    /// <summary>The text of this diff; <c>""</c> for <c>default(Diff)</c>.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Text { get => field ?? string.Empty; init => field = value ?? throw new ArgumentNullException(nameof(Text)); }
        = Text ?? throw new ArgumentNullException(nameof(Text));

    private static Operation ValidateOperation(Operation operation)
        => operation is Operation.Delete or Operation.Insert or Operation.Equal
        ? operation
        : throw new ArgumentOutOfRangeException(nameof(Operation), operation, "Not a defined operation.");

    /// <summary>The text of this diff as a span.</summary>
    public ReadOnlySpan<char> TextSpan => Text.AsSpan();

    /// <summary>The length of the text of this diff.</summary>
    public int TextLength => Text.Length;

    internal static Diff Create(Operation operation, string text) => new(operation, text);

    /// <summary>Create a diff for text that is the same in both texts.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static Diff Equal(string text) => new(Operation.Equal, text);

    /// <summary>Create a diff for text inserted into the second text.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static Diff Insert(string text) => new(Operation.Insert, text);

    /// <summary>Create a diff for text deleted from the first text.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static Diff Delete(string text) => new(Operation.Delete, text);

    /// <summary>Create a diff for text that is the same in both texts.</summary>
    /// <param name="text">The text.</param>
    public static Diff Equal(ReadOnlySpan<char> text) => Equal(text.ToString());

    /// <summary>Create a diff for text inserted into the second text.</summary>
    /// <param name="text">The text.</param>
    public static Diff Insert(ReadOnlySpan<char> text) => Insert(text.ToString());

    /// <summary>Create a diff for text deleted from the first text.</summary>
    /// <param name="text">The text.</param>
    public static Diff Delete(ReadOnlySpan<char> text) => Delete(text.ToString());

    internal Diff Replace(string text) => this with { Text = text };

    internal Diff Append(string text) => this with { Text = Text + text };

    /// <summary>Whether the text of this diff is empty.</summary>
    public bool IsEmpty => TextLength == 0;

    /// <summary>
    /// A readable form of this diff, such as <c>Diff(Insert,"abc")</c>, with line feeds shown as <c>¶</c>.
    /// </summary>
    public override string ToString()
    {
        var prettyText = Text.Replace('\n', '¶');
        return "Diff(" + Operation + ",\"" + prettyText + "\")";
    }

    /// <summary>
    /// Find the differences between two texts.
    /// </summary>
    /// <param name="text1">The old text.</param>
    /// <param name="text2">The new text.</param>
    /// <param name="options">The granularity, cleanup and time limit; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the computation; cancellation throws, it does not shorten the search.</param>
    /// <returns>The diffs that turn <paramref name="text1"/> into <paramref name="text2"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text1"/> or <paramref name="text2"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range, such as a timeout that is not positive.</exception>
    /// <exception cref="NotSupportedException">The granularity is <see cref="DiffGranularity.Word"/> or <see cref="DiffGranularity.Line"/>, which are not implemented yet.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static DiffResult Compute(string text1, string text2, DiffOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (text1 is null) throw new ArgumentNullException(nameof(text1));
        if (text2 is null) throw new ArgumentNullException(nameof(text2));
        options ??= DefaultOptions;
        options.Validate(nameof(options));
        if (options.Granularity != DiffGranularity.Character)
            throw new NotSupportedException($"{options.Granularity} granularity is not supported yet.");
        cancellationToken.ThrowIfCancellationRequested();

        using var engine = new DiffEngine(text1, text2, DiffEngine.Deadline(options.Timeout), cancellationToken);
        engine.Compute(options.LineSpeedup);
        switch (options.Cleanup)
        {
            case DiffCleanup.Semantic:
                engine.CleanupSemantic();
                break;
            case DiffCleanup.Efficiency:
                engine.CleanupEfficiency(options.EditCost);
                break;
        }
        return engine.ToDiffResult();
    }

    private static readonly DiffOptions DefaultOptions = new();

    internal bool IsLargeDelete(int size) => Operation == Operation.Delete && TextLength > size;
}
