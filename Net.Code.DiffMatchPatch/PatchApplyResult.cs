namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The result of <see cref="PatchList.Apply"/>: the resulting text and one outcome per patch of the list.
/// Two results are equal when their texts are equal and their outcomes are equal in the same order.
/// </summary>
public sealed record PatchApplyResult
{
    internal PatchApplyResult(string text, ImmutableArray<PatchOutcome> patches)
    {
        Text = text;
        Patches = patches;
    }

    /// <summary>The text with the patches applied.</summary>
    public string Text { get; }

    /// <summary>One outcome per patch of the list, in list order.</summary>
    public ImmutableArray<PatchOutcome> Patches { get; }

    /// <summary>Whether every patch applied, exactly or fuzzily. <see langword="true"/> for an empty list.</summary>
    public bool AllApplied => Patches.All(p => p.Status is PatchApplyStatus.Exact or PatchApplyStatus.Fuzzy);

    /// <summary>Whether <paramref name="other"/> has the same text and equal outcomes in the same order.</summary>
    /// <param name="other">The result to compare with.</param>
    public bool Equals(PatchApplyResult? other)
        => other is not null && Text == other.Text && Patches.SequenceEqual(other.Patches);

    /// <summary>A hash code computed from the text and the outcomes.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Text);
        foreach (var patch in Patches)
            hash.Add(patch);
        return hash.ToHashCode();
    }
}
