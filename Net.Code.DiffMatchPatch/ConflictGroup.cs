namespace Net.Code.DiffMatchPatch;

/// <summary>
/// A group of edits of two change sets over the same base that conflict, directly or through a chain
/// (see <see cref="ChangeSet.MapThrough"/>): the edits from <paramref name="ThisStart"/> to <paramref name="ThisEnd"/>
/// (exclusive) of one set and from <paramref name="OtherStart"/> to <paramref name="OtherEnd"/> of the other, over the
/// base range from <paramref name="BaseStart"/> to <paramref name="BaseEnd"/>.
/// </summary>
internal readonly record struct ConflictGroup(int ThisStart, int ThisEnd, int OtherStart, int OtherEnd, int BaseStart, int BaseEnd, bool ProducesSameText);
