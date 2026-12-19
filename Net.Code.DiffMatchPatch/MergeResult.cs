using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The result of <see cref="Merge.Compute"/>: the regions over the base text and each side's change set.
/// Conflicts are never resolved by the library: get the merged text with <see cref="TryGetText"/> when there are none,
/// or decide each conflict with <see cref="Resolve"/>.
/// Two results are equal when their regions are equal in the same order and their change sets are equal.
/// </summary>
public sealed record MergeResult
{
    internal MergeResult(ImmutableArray<MergeRegion> regions, ChangeSet ours, ChangeSet theirs)
    {
        Regions = regions;
        Ours = ours;
        Theirs = theirs;
        Conflicts = regions.Where(r => r.Kind == MergeRegionKind.Conflict).ToImmutableArray();
    }

    /// <summary>
    /// The regions, in base order. Their <see cref="MergeRegion.BaseText"/> values concatenate to the base text;
    /// adjacent regions of the same kind other than <see cref="MergeRegionKind.Conflict"/> are combined.
    /// </summary>
    public ImmutableArray<MergeRegion> Regions { get; }

    /// <summary>The regions of kind <see cref="MergeRegionKind.Conflict"/>, in base order.</summary>
    public ImmutableArray<MergeRegion> Conflicts { get; }

    /// <summary>Whether any region is a <see cref="MergeRegionKind.Conflict"/>.</summary>
    public bool HasConflicts => !Conflicts.IsEmpty;

    /// <summary>The edits of ours over the base text.</summary>
    public ChangeSet Ours { get; }

    /// <summary>The edits of theirs over the base text.</summary>
    public ChangeSet Theirs { get; }

    /// <summary>Get the merged text, when there are no conflicts.</summary>
    /// <param name="text">
    /// The merged text: for each region in order, the base text when unchanged, ours' text when ours or both changed it,
    /// and theirs' text when theirs changed it. <see langword="null"/> when there are conflicts.
    /// </param>
    /// <returns><see langword="true"/> when there are no conflicts; otherwise <see langword="false"/>.</returns>
    public bool TryGetText([NotNullWhen(true)] out string? text)
    {
        text = HasConflicts ? null : BuildText(null);
        return text is not null;
    }

    /// <summary>Get the merged text with each conflict replaced by the caller's decision.</summary>
    /// <param name="resolveConflict">Called once for each conflict region, in base order; returns the text to use for it.</param>
    /// <returns>The merged text, as <see cref="TryGetText"/> gives it, with each conflict replaced by what <paramref name="resolveConflict"/> returned.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resolveConflict"/> is null.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="resolveConflict"/> returned null.</exception>
    public string Resolve(Func<MergeRegion, string> resolveConflict)
    {
        if (resolveConflict is null) throw new ArgumentNullException(nameof(resolveConflict));
        return BuildText(resolveConflict);
    }

    private string BuildText(Func<MergeRegion, string>? resolveConflict)
    {
        var text = new StringBuilder();
        foreach (var region in Regions)
        {
            text.Append(region.Kind switch
            {
                MergeRegionKind.Unchanged => region.BaseText,
                MergeRegionKind.Ours or MergeRegionKind.Both => region.OursText,
                MergeRegionKind.Theirs => region.TheirsText,
                _ => resolveConflict!(region)
                    ?? throw new InvalidOperationException($"The function given to {nameof(Resolve)} returned null for the conflict at base offset {region.BaseStart}."),
            });
        }
        return text.ToString();
    }

    /// <summary>Whether <paramref name="other"/> has equal regions in the same order and equal change sets.</summary>
    /// <param name="other">The result to compare with.</param>
    public bool Equals(MergeResult? other)
        => other is not null && Regions.SequenceEqual(other.Regions) && Ours == other.Ours && Theirs == other.Theirs;

    /// <summary>A hash code computed from the regions and the change sets.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var region in Regions)
            hash.Add(region);
        hash.Add(Ours);
        hash.Add(Theirs);
        return hash.ToHashCode();
    }
}
