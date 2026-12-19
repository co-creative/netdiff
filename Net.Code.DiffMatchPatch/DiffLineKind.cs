namespace Net.Code.DiffMatchPatch;

/// <summary>Whether a <see cref="DiffLine"/> is in both texts, only in the old text or only in the new text.</summary>
public enum DiffLineKind
{
    /// <summary>An unchanged line, shown around changes; it is in both texts.</summary>
    Context,

    /// <summary>A line of the old text that is not in the new text.</summary>
    Deleted,

    /// <summary>A line of the new text that is not in the old text.</summary>
    Inserted,
}
