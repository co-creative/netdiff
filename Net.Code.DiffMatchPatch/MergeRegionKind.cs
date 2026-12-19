namespace Net.Code.DiffMatchPatch;

/// <summary>What happened to one region of the base text in a three-way merge (see <see cref="Merge.Compute"/>).</summary>
public enum MergeRegionKind
{
    /// <summary>Neither side changed this part of the base.</summary>
    Unchanged,

    /// <summary>Only ours changed this part of the base.</summary>
    Ours,

    /// <summary>Only theirs changed this part of the base.</summary>
    Theirs,

    /// <summary>Both sides changed this part of the base, to the same text.</summary>
    Both,

    /// <summary>Both sides changed this part of the base, to different texts.</summary>
    Conflict,
}
