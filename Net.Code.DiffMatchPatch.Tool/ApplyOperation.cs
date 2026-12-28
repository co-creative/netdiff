using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>Writes a document with the accepted changes, or refuses and writes nothing (add-review-app, design D6 to D8).</summary>
internal static class ApplyOperation
{
    /// <returns>What was written, in one sentence.</returns>
    /// <exception cref="ToolException">It was refused, or a file cannot be read or written.</exception>
    public static string Run(ProposalStore store, string? encoding, bool partial, string? output)
    {
        // Under the lock, so that the decisions do not change between the checks and the writing.
        string? message = null;
        store.Update(json =>
        {
            var proposal = json is null ? store.Read() : store.Parse(json);
            var document = TextDocument.Read(store.Document, encoding);
            Check(store, proposal, document, partial);

            var target = output ?? store.Document;
            var bytes = document.Encode(proposal.Apply());
            try
            {
                SafeFile.Write(target, bytes);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new ToolException($"The file {target} cannot be written: {e.Message}", inner: e);
            }

            message = Message(target, proposal);
            return null;
        });
        return message!;
    }

    private static void Check(ProposalStore store, Proposal proposal, TextDocument document, bool partial)
    {
        switch (DocumentStatuses.Of(proposal, document.Text))
        {
            case DocumentStatus.Applied:
                throw new ToolException($"{store.Document} already has the accepted changes; nothing was written.", ExitCodes.NotDone);
            case DocumentStatus.Changed:
                throw new ToolException($"{store.Document} changed after the proposal was made; nothing was written. Run 'netdiff review {store.Document}' and rebase the proposal first.", ExitCodes.NotDone);
        }

        var pending = proposal.Changes.Where(change => change.State == ChangeState.Pending).ToList();
        if (pending.Count > 0 && !partial)
        {
            var shown = ReviewView.From(proposal, []).Shown;
            var names = pending.Take(20).Select(change => $"  {change.Id}: {Describe(shown[change.Id])}{Reason(proposal, change)}");
            var rest = pending.Count > 20 ? $"\n  and {pending.Count - 20} more" : "";
            throw new ToolException($"{ReviewWords.Plural(pending.Count, "change")} still to decide; nothing was written. Decide in 'netdiff review {store.Document}', or add --partial to leave {(pending.Count == 1 ? "it" : "them")} out.\n{string.Join('\n', names)}{rest}", ExitCodes.NotDone);
        }
    }

    /// <summary>A change on one line: "old" -> "new".</summary>
    internal static string Describe(ShownChange change) => $"{Quote(change.Old)} -> {Quote(change.New)}";

    private static string Quote(string text)
    {
        var line = text.ReplaceLineEndings("\\n");
        return $"\"{(line.Length > 60 ? line[..57] + "..." : line)}\"";
    }

    private static string Reason(Proposal proposal, ProposedChange change)
        => change.IntentId is null ? " (no reason given)" : $" ({proposal.GetIntent(change.IntentId).Description})";

    private static string Message(string target, Proposal proposal)
    {
        var parts = new List<string> { $"{ReviewWords.Plural(Count(ChangeState.Accepted, ChangeState.Modified), "change")} accepted" };
        Add(Count(ChangeState.Rejected, ChangeState.Superseded), "not taken");
        Add(Count(ChangeState.Pending), "still to decide and left out");
        Add(Count(ChangeState.Stale), "out of date and left out");
        return $"Wrote {target}: {string.Join(", ", parts)}.";

        int Count(params ReadOnlySpan<ChangeState> states)
        {
            var n = 0;
            foreach (var change in proposal.Changes)
            {
                n += states.Contains(change.State) ? 1 : 0;
            }

            return n;
        }

        void Add(int n, string what)
        {
            if (n > 0)
            {
                parts.Add($"{n} {what}");
            }
        }
    }
}
