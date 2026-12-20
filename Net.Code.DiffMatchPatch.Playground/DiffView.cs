using System.Globalization;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>The Diff tab's inputs: two texts, the granularity and the cleanup (the playground's defaults).</summary>
public sealed record DiffInput(string A, string B)
{
    public DiffGranularity Granularity { get; init; } = DiffGranularity.Character;

    public DiffCleanup Cleanup { get; init; } = DiffCleanup.Semantic;
}

/// <summary>
/// The Diff tab's view model (design D6): the diff, the <see cref="UnifiedDiff"/> with inline changes at the chosen
/// granularity (Word for Line, which inline changes do not take), and the delta, patch and unified diff texts the library
/// writes. Null results when the input is too large (design D7).
/// </summary>
internal sealed record DiffView
{
    /// <summary>The longest text the Visual mode computes on (design D7, set in the spike).</summary>
    public const int InputLimit = Limits.InputLimit;

    /// <summary>The diff's time limit: past it the library returns a valid but less minimal diff (design D7).</summary>
    public static TimeSpan? Timeout => Limits.Timeout;

    public bool TooLarge { get; private init; }

    public string? Message { get; private init; }

    public DiffResult? Diffs { get; private init; }

    public UnifiedDiff? Unified { get; private init; }

    public string Delta { get; private init; } = string.Empty;

    public string PatchText { get; private init; } = string.Empty;

    public string UnifiedText { get; private init; } = string.Empty;

    public int EqualLength { get; private init; }

    public int DeletedLength { get; private init; }

    public int InsertedLength { get; private init; }

    public static DiffView Compute(DiffInput input)
    {
        if (Limits.TooLarge(out var message, input.A, input.B))
        {
            return new DiffView { TooLarge = true, Message = message };
        }

        var diffs = Diff.Compute(input.A, input.B, new DiffOptions { Granularity = input.Granularity, Cleanup = input.Cleanup, Timeout = Timeout });
        var inline = input.Granularity == DiffGranularity.Line ? DiffGranularity.Word : input.Granularity;
        var unified = UnifiedDiff.Create(input.A, input.B, new UnifiedDiffOptions { InlineGranularity = inline });
        return new DiffView
        {
            Diffs = diffs,
            Unified = unified,
            Delta = diffs.ToDelta(),
            PatchText = Patch.FromDiffs(input.A, diffs).ToText(),
            UnifiedText = unified.ToText(),
            EqualLength = Length(diffs, Operation.Equal),
            DeletedLength = Length(diffs, Operation.Delete),
            InsertedLength = Length(diffs, Operation.Insert),
        };
    }

    private static int Length(DiffResult diffs, Operation operation) => diffs.Where(d => d.Operation == operation).Sum(d => d.TextLength);
}

/// <summary>The Visual mode's limits (design D7), measured in the spike (design.md, Spike).</summary>
internal static class Limits
{
    /// <summary>The longest text, in characters, the Visual mode computes on.</summary>
    public const int InputLimit = 200_000;

    /// <summary>The pause in typing, in milliseconds, before the Visual mode recomputes.</summary>
    public const int RecomputePause = 300;

    /// <summary>The time limit of a diff.</summary>
    public static TimeSpan? Timeout { get; } = TimeSpan.FromSeconds(2);

    /// <summary>Whether a text is over the limit, with the message the tab shows.</summary>
    public static bool TooLarge(out string? message, params string[] texts)
    {
        var longest = texts.Max(text => text.Length);
        message = longest > InputLimit
            ? string.Create(CultureInfo.InvariantCulture, $"A text has {longest:N0} characters; the playground computes on texts of up to {InputLimit:N0}.")
            : null;
        return message is not null;
    }
}
