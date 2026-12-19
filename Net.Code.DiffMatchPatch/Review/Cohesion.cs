using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>How the changes of an <see cref="Intent"/> are decided.</summary>
[Experimental("DMP0001")]
public enum Cohesion
{
    /// <summary>
    /// The intent is decided as a whole, with <see cref="Proposal.AcceptIntent"/>, <see cref="Proposal.RejectIntent"/>
    /// and <see cref="Proposal.ReopenIntent"/>, when it has more than one change. The default.
    /// </summary>
    Atomic,

    /// <summary>Each change of the intent is decided on its own.</summary>
    Divisible,
}
