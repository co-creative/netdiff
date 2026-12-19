namespace Net.Code.DiffMatchPatch;

/// <summary>
/// One region of a three-way merge (see <see cref="Merge.Compute"/>): a range of the base text and what each side made
/// of it. All offsets are UTF-16 code units. Two regions are equal when all their values are equal.
/// </summary>
public sealed record MergeRegion
{
    internal MergeRegion(MergeRegionKind kind, int baseStart, string baseText, string oursText, string theirsText, int oursStart, int theirsStart)
    {
        Kind = kind;
        BaseStart = baseStart;
        BaseText = baseText;
        OursText = oursText;
        TheirsText = theirsText;
        OursStart = oursStart;
        TheirsStart = theirsStart;
    }

    /// <summary>Which side changed this region, if any, and whether the two sides conflict here.</summary>
    public MergeRegionKind Kind { get; }

    /// <summary>The offset of the region in the base text.</summary>
    public int BaseStart { get; }

    /// <summary>The length of the region in the base text; 0 for an insertion.</summary>
    public int BaseLength => BaseText.Length;

    /// <summary>The region's text in the base.</summary>
    public string BaseText { get; }

    /// <summary>What ours made of the region: <see cref="BaseText"/> when ours did not change it.</summary>
    public string OursText { get; }

    /// <summary>What theirs made of the region: <see cref="BaseText"/> when theirs did not change it.</summary>
    public string TheirsText { get; }

    /// <summary>The offset of <see cref="OursText"/> in ours.</summary>
    public int OursStart { get; }

    /// <summary>The offset of <see cref="TheirsText"/> in theirs.</summary>
    public int TheirsStart { get; }
}
