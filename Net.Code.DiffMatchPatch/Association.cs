namespace Net.Code.DiffMatchPatch;

/// <summary>
/// Which side a position is attached to when text is inserted or replaced at it, for
/// <see cref="ChangeSet.MapPosition"/>, <see cref="ChangeSet.MapRange"/> and <see cref="MapThroughOptions.InsertionAssociation"/>.
/// </summary>
public enum Association
{
    /// <summary>
    /// The position is attached to the character before it: text inserted at the position ends up after it.
    /// </summary>
    Before,

    /// <summary>
    /// The position is attached to the character after it: text inserted at the position ends up before it.
    /// </summary>
    After,
}
