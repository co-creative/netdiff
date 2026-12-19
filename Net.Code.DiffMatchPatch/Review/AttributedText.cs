using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>The text <see cref="Proposal.Render"/> produces from a proposal's base and decisions.</summary>
[Experimental("DMP0001")]
public sealed record AttributedText
{
    internal AttributedText(string text) => Text = text;

    /// <summary>The rendered text.</summary>
    public string Text { get; }
}
