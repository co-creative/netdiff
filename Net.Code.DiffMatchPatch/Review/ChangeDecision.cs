namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// The decision on one change of a <see cref="Proposal"/>: its state, the reviewer's text when it is
/// <see cref="ChangeState.Modified"/>, and the decision's metadata.
/// </summary>
internal readonly record struct ChangeDecision(ChangeState State, string? NewText, DecisionMetadata? Metadata);
