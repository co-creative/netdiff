using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>How a document relates to its proposal.</summary>
internal enum DocumentStatus
{
    /// <summary>It is the text the proposal was made for.</summary>
    Matches,

    /// <summary>It is that text with the accepted changes: the result was applied.</summary>
    Applied,

    /// <summary>It is another text.</summary>
    Changed,
}

internal static class DocumentStatuses
{
    public static DocumentStatus Of(Proposal proposal, string text)
        => text == proposal.Base ? DocumentStatus.Matches
            : text == proposal.Apply() ? DocumentStatus.Applied
            : DocumentStatus.Changed;
}
