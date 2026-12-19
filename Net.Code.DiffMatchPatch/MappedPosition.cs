namespace Net.Code.DiffMatchPatch;

/// <summary>A position of a base text mapped through a change set, as returned by <see cref="ChangeSet.MapPosition"/>.</summary>
/// <param name="Position">The corresponding offset in the new text.</param>
/// <param name="IsDeleted">Whether the position lay strictly inside a replaced or deleted range of the base.</param>
public readonly record struct MappedPosition(int Position, bool IsDeleted);
