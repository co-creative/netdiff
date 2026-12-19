using System.Buffers;
using static Net.Code.DiffMatchPatch.Operation;

namespace Net.Code.DiffMatchPatch;

/// <summary>
/// One patch: a change with its surrounding context, located by its position in the text before and after the change.
/// Two patches are equal when their positions, lengths and diffs are equal.
/// </summary>
/// <param name="Start1">The start of the patched range in the first text.</param>
/// <param name="Length1">The length of the patched range in the first text.</param>
/// <param name="Start2">The start of the patched range in the second text.</param>
/// <param name="Length2">The length of the patched range in the second text.</param>
/// <param name="Diffs">The context and the changes.</param>
/// <exception cref="ArgumentException"><paramref name="Diffs"/> is a default (uninitialized) array.</exception>
public sealed record Patch(int Start1, int Length1, int Start2, int Length2, ImmutableArray<Diff> Diffs)
{
    /// <summary>The context and the changes, in order.</summary>
    /// <exception cref="ArgumentException">The value is a default (uninitialized) array.</exception>
    public ImmutableArray<Diff> Diffs { get; init => field = Validate(value); } = Validate(Diffs);

    private static ImmutableArray<Diff> Validate(ImmutableArray<Diff> diffs)
        => diffs.IsDefault ? throw new ArgumentException("The diffs must be initialized.", nameof(Diffs)) : diffs;

    /// <summary>Whether <paramref name="other"/> has the same positions, lengths and diffs.</summary>
    /// <param name="other">The patch to compare with.</param>
    public bool Equals(Patch? other)
        => other is not null
        && Start1 == other.Start1 && Length1 == other.Length1
        && Start2 == other.Start2 && Length2 == other.Length2
        && Diffs.SequenceEqual(other.Diffs);

    /// <summary>A hash code computed from the positions, lengths and diffs.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Start1);
        hash.Add(Length1);
        hash.Add(Start2);
        hash.Add(Length2);
        foreach (var diff in Diffs)
            hash.Add(diff);
        return hash.ToHashCode();
    }

    internal Patch Bump(int length) => this with { Start1 = Start1 + length, Start2 = Start2 + length };

    internal bool IsEmpty => Diffs.IsEmpty;
    internal bool StartsWith(Operation operation) => Diffs[0].Operation == operation;
    internal bool EndsWith(Operation operation) => Diffs[^1].Operation == operation;

    internal Patch AddPaddingInFront(string padding)
    {
        (var s1, var l1, var s2, var l2, var diffs) = this;

        var builder = diffs.ToBuilder();
        (s1, l1, s2, l2) = AddPaddingInFront(builder, s1, l1, s2, l2, padding);

        return new Patch(s1, l1, s2, l2, builder.ToImmutable());
    }

    internal Patch AddPaddingAtEnd(string padding)
    {
        (var s1, var l1, var s2, var l2, var diffs) = this;

        var builder = diffs.ToBuilder();
        (s1, l1, s2, l2) = AddPaddingAtEnd(builder, s1, l1, s2, l2, padding);

        return new Patch(s1, l1, s2, l2, builder.ToImmutable());
    }

    internal Patch AddPadding(string padding)
    {
        (var s1, var l1, var s2, var l2, var diffs) = this;

        var builder = diffs.ToBuilder();
        (s1, l1, s2, l2) = AddPaddingInFront(builder, s1, l1, s2, l2, padding);
        (s1, l1, s2, l2) = AddPaddingAtEnd(builder, s1, l1, s2, l2, padding);

        return new Patch(s1, l1, s2, l2, builder.ToImmutable());
    }

    private (int s1, int l1, int s2, int l2) AddPaddingInFront(ImmutableArray<Diff>.Builder builder, int s1, int l1, int s2, int l2, string padding)
    {
        if (!StartsWith(Equal))
        {
            builder.Insert(0, Diff.Equal(padding));
            return (s1 - padding.Length, l1 + padding.Length, s2 - padding.Length, l2 + padding.Length);
        }
        else if (padding.Length > Diffs[0].Text.Length)
        {
            var firstDiff = Diffs[0];
            var extraLength = padding.Length - firstDiff.Text.Length;
            var text = padding[firstDiff.Text.Length..] + firstDiff.Text;

            builder.RemoveAt(0);
            builder.Insert(0, firstDiff.Replace(text));
            return (s1 - extraLength, l1 + extraLength, s2 - extraLength, l2 + extraLength);
        }
        else
        {
            return (s1, l1, s2, l2);
        }

    }

    private (int s1, int l1, int s2, int l2) AddPaddingAtEnd(ImmutableArray<Diff>.Builder builder, int s1, int l1, int s2, int l2, string padding)
    {
        if (!EndsWith(Equal))
        {
            builder.Add(Diff.Equal(padding));
            return (s1, l1 + padding.Length, s2, l2 + padding.Length);
        }
        else if (padding.Length > Diffs[^1].Text.Length)
        {
            var lastDiff = Diffs[^1];
            var extraLength = padding.Length - lastDiff.Text.Length;
            var text = lastDiff.Text + padding[..extraLength];

            builder.RemoveAt(builder.Count - 1);
            builder.Add(lastDiff.Replace(text));

            return (s1, l1 + extraLength, s2, l2 + extraLength);
        }
        else
        {
            return (s1, l1, s2, l2);
        }

    }

    /// <summary>
    /// Generate GNU diff's format.
    /// Header: @@ -382,8 +481,9 @@
    /// Indices are printed as 1-based, not 0-based.
    /// </summary>
    /// <returns>The patch in the patch text format.</returns>
    public override string ToString()
    {

        var coords1 = Length1 switch
        {
            0 => Start1 + ",0",
            1 => Convert.ToString(Start1 + 1),
            _ => Start1 + 1 + "," + Length1
        };

        var coords2 = Length2 switch
        {
            0 => Start2 + ",0",
            1 => Convert.ToString(Start2 + 1),
            _ => Start2 + 1 + "," + Length2
        };

        var text = new StringBuilder()
            .Append("@@ -")
            .Append(coords1)
            .Append(" +")
            .Append(coords2)
            .Append(" @@\n");

        // Escape the body of the patch with %xx notation.
        foreach (var aDiff in Diffs)
        {
            text.Append((char)aDiff.Operation);
            text.AppendUrlEncoded(aDiff.TextSpan).Append('\n');
        }

        return text.ToString();
    }
    /// <summary>
    /// Compute the patches that turn <paramref name="text1"/> into <paramref name="text2"/>. The texts are diffed with
    /// the line speed-up, the diff is cleaned up for readability and then for efficiency, and the patches are made from it.
    /// </summary>
    /// <param name="text1">The old text.</param>
    /// <param name="text2">The new text.</param>
    /// <param name="options">The time limit, edit cost and margin; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the computation; cancellation throws, it does not shorten the search.</param>
    /// <returns>The patches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text1"/> or <paramref name="text2"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static PatchList Compute(string text1, string text2, PatchOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (text1 is null) throw new ArgumentNullException(nameof(text1));
        if (text2 is null) throw new ArgumentNullException(nameof(text2));
        options ??= DefaultOptions;
        options.Validate(nameof(options));
        cancellationToken.ThrowIfCancellationRequested();

        using var engine = new DiffEngine(text1, text2, DiffEngine.Deadline(options.Timeout), cancellationToken);
        engine.Compute(checklines: true);
        engine.CleanupSemantic();
        engine.CleanupEfficiency(options.EditCost);
        return FromDiffs(text1, engine.ToList(), options.Margin);
    }

    private static readonly PatchOptions DefaultOptions = new();

    /// <summary>
    /// Compute a list of patches to turn text1 into text2.
    /// text1 will be derived from the provided Diffs.
    /// </summary>
    /// <param name="diffs">The diffs from text1 to text2.</param>
    /// <returns>The patches, with a margin of 4.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="diffs"/> is null.</exception>
    public static PatchList FromDiffs(IEnumerable<Diff> diffs)
    {
        if (diffs is null) throw new ArgumentNullException(nameof(diffs));
        return FromDiffs(diffs.Text1(), diffs);
    }

    /// <summary>
    /// Compute a list of patches to turn text1 into text2.
    /// text2 is not provided, Diffs are the delta between text1 and text2.
    /// </summary>
    /// <param name="text1">The first text.</param>
    /// <param name="diffs">The diffs from <paramref name="text1"/> to text2.</param>
    /// <param name="patchMargin">The number of characters of context around each change (the original's <c>Patch_Margin</c>).
    /// Before the margin is added, the context grows until the patch occurs only once in the text. Must not be negative.</param>
    /// <returns>The patches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text1"/> or <paramref name="diffs"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="patchMargin"/> is negative.</exception>
    public static PatchList FromDiffs(string text1, IEnumerable<Diff> diffs, int patchMargin = 4)
    {
        if (text1 is null) throw new ArgumentNullException(nameof(text1));
        if (diffs is null) throw new ArgumentNullException(nameof(diffs));
        if (patchMargin < 0) throw new ArgumentOutOfRangeException(nameof(patchMargin), patchMargin, "The patch margin must not be negative.");
        var list = diffs as IReadOnlyList<Diff> ?? diffs.ToList();
        if (list.Count == 0)
        {
            return PatchList.Empty;
        }

        // Length of text2 (the result of applying all diffs to text1).
        var text2Length = text1.Length;
        foreach (var d in list)
        {
            if (d.Operation == Insert) text2Length += d.TextLength;
            else if (d.Operation == Delete) text2Length -= d.TextLength;
        }

        // Start with text1 (prepatch text) and apply the diffs until we arrive at
        // text2 (postpatch text). We recreate the patches one by one to determine
        // context info. Unlike Unidiff, our patch lists have a rolling context:
        // each patch's context is taken from the text with all previous patches applied.
        // After applying the diffs up to position o1 in text1 and o2 in text2, that text is
        // text2[..o2] + text1[o1..]. text2 is built up in a buffer as the diffs are processed.
        var pool = ArrayPool<char>.Shared;
        var text2 = pool.Rent(Math.Max(1, text2Length));
        var prepatch = pool.Rent(Math.Max(1, text1.Length + text2Length));
        try
        {
            text1.CopyTo(0, prepatch, 0, text1.Length);
            var prepatchLength = text1.Length;
            var original1 = 0; // position in text1
            var original2 = 0; // position in text2

            var charCount1 = 0;  // Number of characters into the prepatch text.
            var charCount2 = 0;  // Number of characters into the postpatch text.
            var patches = ImmutableArray.CreateBuilder<Patch>();
            var newdiffs = ImmutableArray.CreateBuilder<Diff>();
            int start1 = 0, length1 = 0, start2 = 0, length2 = 0;
            for (var index = 0; index < list.Count; index++)
            {
                var aDiff = list[index];
                if (newdiffs.Count == 0 && aDiff.Operation != Equal)
                {
                    // A new patch starts here.
                    start1 = charCount1;
                    start2 = charCount2;
                }

                switch (aDiff.Operation)
                {
                    case Insert:
                        newdiffs.Add(aDiff);
                        length2 += aDiff.TextLength;
                        break;
                    case Delete:
                        length1 += aDiff.TextLength;
                        newdiffs.Add(aDiff);
                        break;
                    case Equal:
                        if (aDiff.TextLength <= 2 * patchMargin && newdiffs.Count > 0 && index != list.Count - 1)
                        {
                            // Small equality inside a patch.
                            newdiffs.Add(aDiff);
                            length1 += aDiff.TextLength;
                            length2 += aDiff.TextLength;
                        }

                        if (aDiff.TextLength >= 2 * patchMargin && newdiffs.Count > 0)
                        {
                            // Time for a new patch.
                            (start1, length1, start2, length2) = newdiffs.AddContext(prepatch.AsSpan(0, prepatchLength), start1, length1, start2, length2, patchMargin);
                            patches.Add(new Patch(start1, length1, start2, length2, newdiffs.ToImmutable()));
                            start1 = start2 = length1 = length2 = 0;
                            newdiffs.Clear();
                            // Update prepatch text & pos to reflect the application of the
                            // just completed patch: text2[..original2] + text1[original1..]
                            text2.AsSpan(0, original2).CopyTo(prepatch);
                            text1.CopyTo(original1, prepatch, original2, text1.Length - original1);
                            prepatchLength = original2 + text1.Length - original1;
                            charCount1 = charCount2;
                        }
                        break;
                }

                // Update the current character counts.
                if (aDiff.Operation != Insert)
                {
                    charCount1 += aDiff.TextLength;
                    original1 += aDiff.TextLength;
                }
                if (aDiff.Operation != Delete)
                {
                    charCount2 += aDiff.TextLength;
                    aDiff.TextSpan.CopyTo(text2.AsSpan(original2));
                    original2 += aDiff.TextLength;
                }
            }
            // Pick up the leftover patch if not empty.
            if (newdiffs.Count > 0)
            {
                (start1, length1, start2, length2) = newdiffs.AddContext(prepatch.AsSpan(0, prepatchLength), start1, length1, start2, length2, patchMargin);
                patches.Add(new Patch(start1, length1, start2, length2, newdiffs.ToImmutable()));
            }
            return new PatchList(patches.ToImmutable());
        }
        finally
        {
            pool.Return(text2);
            pool.Return(prepatch);
        }
    }

}
