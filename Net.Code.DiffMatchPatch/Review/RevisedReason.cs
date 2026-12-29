using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Why an intent changes what it changes: the description and rationale an answer to a reviewer gives it
/// (<see cref="Proposal.Revise"/>), and those it had before (<see cref="Intent.EarlierReasons"/>). Two reasons are equal
/// when their members are equal.
/// </summary>
/// <param name="Description">What the intent does, the new <see cref="Intent.Description"/>.</param>
[Experimental("DMP0001")]
public sealed record RevisedReason(string Description)
{
    /// <summary>What the intent does, the new <see cref="Intent.Description"/>.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Description { get; init => field = value ?? throw new ArgumentNullException(nameof(Description)); }
        = Description ?? throw new ArgumentNullException(nameof(Description));

    /// <summary>Why, the new <see cref="Intent.Rationale"/>; <see langword="null"/> leaves the intent without one.</summary>
    public string? Rationale { get; init; }
}
