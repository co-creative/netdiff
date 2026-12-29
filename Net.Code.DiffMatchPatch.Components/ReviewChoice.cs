using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>
/// The change the reader looks at, with its reason: one at a time (changes-beside-the-text, design D4, D5). It follows the
/// review from version to version, and keeps what the reader is writing.
/// </summary>
public sealed class ReviewChoice
{
    private ReviewView? _view;

    public ReviewDrafts Drafts { get; } = new();

    public ImmutableArray<ReviewGroup> Groups { get; private set; } = [];

    /// <summary>The changes that have a card, in the order of the text.</summary>
    public ImmutableArray<(ProposedChange Change, ReviewGroup Group)> Cards { get; private set; } = [];

    /// <summary>The chosen change.</summary>
    public string? Current { get; private set; }

    /// <summary>The key of the open reason: that of the chosen change, or one without a change in the text.</summary>
    public string? Open { get; private set; }

    /// <summary>The changes with the same reason as the chosen one.</summary>
    public ImmutableHashSet<string> Related { get; private set; } = [];

    /// <summary>Takes the version that is shown now. The chosen change can be gone: revised, or no longer in the text.</summary>
    public void Follow(ReviewView view)
    {
        if (ReferenceEquals(_view, view))
        {
            return;
        }

        _view = view;
        if (view.Proposal is not { } proposal)
        {
            (Groups, Cards) = ([], []);
            Set(null, null);
            return;
        }

        Drafts.Follow(proposal.Base);
        Groups = ReviewGroup.Of(proposal);
        var cards = Groups.SelectMany(group => group.Changes.Select(change => (Change: change, Group: group))).ToDictionary(card => card.Change.Id, StringComparer.Ordinal);
        Cards = [.. view.Order.Select(id => cards[id])];
        Set(Current is not null && view.Order.Contains(Current) ? Current : null, Open);
    }

    /// <summary>Chooses a change, or none.</summary>
    public void Choose(string? id) => Set(id, null);

    /// <summary>Chooses the next change of a reason.</summary>
    /// <returns>The change; null when the reason has none in the text, and is only opened.</returns>
    public string? ChooseNext(string key)
    {
        var next = Groups.FirstOrDefault(group => group.Key == key)?.After(Current, _view!.Order);
        Set(next, key);
        return next;
    }

    /// <summary>The next (1) or the previous (-1) change in the text, and after the last the first; null when there is none.</summary>
    public string? Beside(int step)
    {
        var at = Current is null ? -1 : Cards.IndexOf(Cards.FirstOrDefault(card => card.Change.Id == Current));
        return Cards.IsEmpty ? null : Cards[at < 0 ? (step > 0 ? 0 : Cards.Length - 1) : (at + step + Cards.Length) % Cards.Length].Change.Id;
    }

    /// <summary>Drops what was written about what is decided now.</summary>
    public void Decided(ReviewAction action)
    {
        Drafts.Forget(action.Id);
        foreach (var change in Groups.Where(group => group.Key == action.Id || (group.Intent is null && action.Id == ReviewAction.UnexplainedId)).SelectMany(group => group.Changes))
        {
            Drafts.Forget(change.Id);
        }
    }

    private void Set(string? current, string? open)
    {
        Current = current;
        var chosen = current is null ? null : Groups.First(group => group.Changes.Any(change => change.Id == current));
        Open = chosen?.Key ?? open;
        Related = chosen is null ? [] : [.. chosen.Changes.Select(change => change.Id)];
    }
}
