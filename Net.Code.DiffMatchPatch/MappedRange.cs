namespace Net.Code.DiffMatchPatch;

/// <summary>A range of a base text mapped through a change set, as returned by <see cref="ChangeSet.MapRange"/>.</summary>
/// <param name="Start">The start of the range in the new text.</param>
/// <param name="Length">The length of the range in the new text.</param>
/// <param name="Kind">How the edits affect the range.</param>
public readonly record struct MappedRange(int Start, int Length, MappedRangeKind Kind);
