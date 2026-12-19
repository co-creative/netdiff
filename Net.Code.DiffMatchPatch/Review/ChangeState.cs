using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>The state of a <see cref="ProposedChange"/> in a <see cref="Proposal"/>.</summary>
[Experimental("DMP0001")]
public enum ChangeState
{
    /// <summary>Not decided yet.</summary>
    Pending,

    /// <summary>Accepted as proposed.</summary>
    Accepted,

    /// <summary>
    /// Accepted with a replacement the reviewer wrote: <see cref="ProposedChange.NewText"/> is the reviewer's text and
    /// <see cref="ProposedChange.ProposedText"/> the text that was proposed.
    /// </summary>
    Modified,

    /// <summary>Rejected.</summary>
    Rejected,

    /// <summary>Set aside because another change of its choice group was chosen.</summary>
    Superseded,

    /// <summary>The base changed inside the change's range and the change could not be placed again; set only by a rebase.</summary>
    Stale,

    /// <summary>The base already contains the change's result; set only by a rebase.</summary>
    AlreadyApplied,
}
