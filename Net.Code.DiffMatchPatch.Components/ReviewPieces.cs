using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>
/// The base of a proposal with its changes in place, each widened to whole words (review-tab-walkthrough, design D2): the
/// library keeps only the words that differ, and a number with separators is several: "50,000" to "5,000" is "50" to "5".
/// </summary>
internal static class ReviewPieces
{
    public static (ImmutableArray<ReviewPiece> Pieces, ImmutableDictionary<string, ShownChange> Shown) Of(Proposal proposal)
    {
        var text = proposal.Base;
        var pieces = ImmutableArray.CreateBuilder<ReviewPiece>();
        var shown = ImmutableDictionary.CreateBuilder<string, ShownChange>(StringComparer.Ordinal);
        var placed = new List<ProposedChange>();
        foreach (var change in proposal.Changes)
        {
            if (change.State is ChangeState.Stale or ChangeState.AlreadyApplied || change.StaleRange is not null)
            {
                // Not in the text: its card shows what the agent asked for.
                shown[change.Id] = new ShownChange(change.Origin?.Edit.Find ?? string.Empty, change.Origin?.Edit.Replace ?? change.NewText);
            }
            else
            {
                placed.Add(change);
            }
        }

        var groups = Groups(placed);
        var at = 0;
        for (var i = 0; i < groups.Count; i++)
        {
            var (start, end) = Widen(text, groups[i], at, i + 1 < groups.Count ? groups[i + 1].Start : text.Length);
            foreach (var change in groups[i].Changes)
            {
                var (before, after) = (text[start..change.Start], text[change.End..end]);
                shown[change.Id] = new ShownChange(text[start..end], before + change.NewText + after, before, after);
            }

            Add(new ReviewPiece(PieceKind.Base, text[at..start]));
            AddGroup(groups[i].Changes, text[start..end]);
            at = end;
        }

        Add(new ReviewPiece(PieceKind.Base, text[at..]));
        return (pieces.ToImmutable(), shown.ToImmutable());

        void AddGroup(List<ProposedChange> changes, string old)
        {
            var chosen = changes.FirstOrDefault(change => change.State is ChangeState.Accepted or ChangeState.Modified);
            var visible = chosen is not null ? [chosen] : changes.Where(change => change.State == ChangeState.Pending).ToList();
            if (visible.Count == 0)
            {
                Add(new ReviewPiece(PieceKind.Kept, old, changes[0].Id, changes[0].State));
                return;
            }

            Add(new ReviewPiece(PieceKind.Deleted, old, visible[0].Id, visible[0].State));
            foreach (var change in visible)
            {
                Add(new ReviewPiece(PieceKind.Inserted, shown[change.Id].New, change.Id, change.State, visible.Count > 1));
            }
        }

        void Add(ReviewPiece piece)
        {
            if (piece.Text.Length > 0)
            {
                pieces.Add(piece);
            }
        }
    }

    // Changes of a choice may overlap: those that do are shown at one place.
    private static List<(int Start, int End, List<ProposedChange> Changes)> Groups(List<ProposedChange> placed)
    {
        var groups = new List<(int Start, int End, List<ProposedChange> Changes)>();
        foreach (var change in placed)
        {
            if (groups.Count > 0 && groups[^1] is var last
                && (change.Start < last.End || (change.ChoiceKey is not null && change.Start == last.Start && last.Changes[0].ChoiceKey == change.ChoiceKey)))
            {
                last.Changes.Add(change);
                groups[^1] = last with { End = Math.Max(last.End, change.End) };
            }
            else
            {
                groups.Add((change.Start, change.End, [change]));
            }
        }

        return groups;
    }

    // Only a side that cuts a word is widened, and never into the changes next to it.
    private static (int Start, int End) Widen(string text, (int Start, int End, List<ProposedChange> Changes) group, int from, int to)
    {
        var (start, end, changes) = group;
        var old = text[start..end];
        if ((old.Length > 0 && IsWord(text, start)) || changes.Any(change => change.NewText.Length > 0 && char.IsLetterOrDigit(change.NewText[0])))
        {
            while (start > from && IsWord(text, start - 1))
            {
                start--;
            }
        }

        if ((old.Length > 0 && IsWord(text, end - 1)) || changes.Any(change => change.NewText.Length > 0 && char.IsLetterOrDigit(change.NewText[^1])))
        {
            while (end < to && IsWord(text, end))
            {
                end++;
            }
        }

        return (start, end);
    }

    // A separator between digits and a percent sign after one are part of the number: 50,000 and 8%.
    private static bool IsWord(string text, int i)
        => char.IsLetterOrDigit(text[i]) || text[i] == '_'
            || (text[i] == '%' && i > 0 && char.IsDigit(text[i - 1]))
            || (text[i] is ',' or '.' && i > 0 && i + 1 < text.Length && char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1]));
}
