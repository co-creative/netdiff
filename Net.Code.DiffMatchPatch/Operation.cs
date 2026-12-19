namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The kind of a <see cref="Diff"/>. Each value is the character that marks it in the patch text format.
/// </summary>
public enum Operation
{
    /// <summary>The text is deleted from the first text.</summary>
    Delete = '-',

    /// <summary>The text is inserted into the second text.</summary>
    Insert = '+',

    /// <summary>The text is the same in both texts.</summary>
    Equal = ' '
}
