using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>The status of an <see cref="Intent"/>, derived from its changes and dependencies by <see cref="Proposal.GetIntentStatus"/>.</summary>
[Experimental("DMP0001")]
public enum IntentStatus
{
    /// <summary>Every change of the intent is pending or stale, or the intent has no changes.</summary>
    Pending,

    /// <summary>Every change of the intent is accepted, modified or already applied.</summary>
    Accepted,

    /// <summary>Every change of the intent is rejected.</summary>
    Rejected,

    /// <summary>The intent's changes have different states.</summary>
    Partial,

    /// <summary>An intent this intent requires is rejected, blocked or superseded.</summary>
    Blocked,

    /// <summary>Every change of the intent is superseded by another change of its choice group.</summary>
    Superseded,
}
