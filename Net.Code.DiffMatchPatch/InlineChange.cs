namespace Net.Code.DiffMatchPatch;

/// <summary>
/// A range of a <see cref="DiffLine.Text"/> that was deleted from a deleted line or inserted into an inserted line,
/// as found by the inline diff of <see cref="UnifiedDiff.Create"/>. Offsets are UTF-16 code units.
/// </summary>
/// <param name="Start">The offset of the range in the line's text.</param>
/// <param name="Length">The length of the range; never 0.</param>
public readonly record struct InlineChange(int Start, int Length);
