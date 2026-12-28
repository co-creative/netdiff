namespace Net.Code.DiffMatchPatch.Tool.Mcp;

/// <summary>What the person allowed when they configured the server; no tool can change it.</summary>
/// <param name="Roots">The folders the tools may use.</param>
/// <param name="AllowWrite">Whether proposals are stored. A document is never written by a tool.</param>
/// <param name="Producer">The name of the agent (add-agent-review-loop, design D13), or null.</param>
/// <param name="OpenReview">Opens the page of a review for the person (D7), or null.</param>
internal sealed record McpSettings(RootPolicy Roots, bool AllowWrite, string? Producer, Action<Uri>? OpenReview)
{
    /// <exception cref="ToolException">A root is not a folder, or the options do not go together.</exception>
    public static McpSettings Create(IReadOnlyList<string> roots, bool allowWrite, string? producer, Action<Uri>? openReview, string? workingDirectory = null)
        => openReview is not null && !allowWrite
            ? throw new ToolException("--open needs --allow-write: without it no proposal is stored, and there is nothing to review.")
            : new McpSettings(RootPolicy.Create(roots, workingDirectory ?? Directory.GetCurrentDirectory()), allowWrite, AgentInput.CheckName(producer), openReview);
}
