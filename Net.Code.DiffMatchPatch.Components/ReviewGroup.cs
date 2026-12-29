using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>A reason with its changes, or, without an <see cref="Intent"/>, the changes nobody gave a reason for.</summary>
public sealed record ReviewGroup(Intent? Intent, ImmutableArray<ProposedChange> Changes)
{
    /// <summary>The id of the intent; empty for the changes without one.</summary>
    public string Key => Intent?.Id ?? string.Empty;

    public string Title => Intent?.Description ?? "No reason given";

    /// <summary>Whether its changes are only decided together.</summary>
    public bool Together => Intent?.Cohesion == Cohesion.Atomic && Changes.Length > 1;

    /// <summary>Whether its changes are alternatives to choose from.</summary>
    public bool IsChoice => Changes.All(change => change.ChoiceKey is not null);

    /// <summary>The number of changes still to decide.</summary>
    public int Pending => Changes.Count(change => change.State == ChangeState.Pending);

    /// <summary>The reasons of a proposal that have changes, in its order, and then the changes without one.</summary>
    public static ImmutableArray<ReviewGroup> Of(Proposal proposal)
    {
        var changes = proposal.Changes.ToLookup(change => change.IntentId ?? string.Empty, StringComparer.Ordinal);
        return [.. proposal.Intents.Select(intent => new ReviewGroup(intent, [.. changes[intent.Id]]))
            .Append(new ReviewGroup(null, [.. changes[string.Empty]]))
            .Where(group => !group.Changes.IsEmpty)];
    }

    /// <summary>The ids of its changes that have a place in the text, in the order of the text.</summary>
    /// <param name="order">The ids of all the changes in the text, in its order.</param>
    public ImmutableArray<string> In(ImmutableArray<string> order)
    {
        var ids = Changes.Select(change => change.Id).ToHashSet(StringComparer.Ordinal);
        return [.. order.Where(ids.Contains)];
    }

    /// <summary>
    /// The change to go to when the reader asks for this reason again: the one after <paramref name="current"/>, and after
    /// the last the first. Null when none is in the text.
    /// </summary>
    public string? After(string? current, ImmutableArray<string> order)
        => In(order) is { IsEmpty: false } ids ? ids[(current is null ? 0 : ids.IndexOf(current) + 1) % ids.Length] : null;

    /// <summary>Where the reader is, "2 of 3", or how many changes there are.</summary>
    public string Where(string? current, ImmutableArray<string> order)
    {
        var ids = In(order);
        return current is not null && ids.IndexOf(current) is var at and >= 0
            ? $"{at + 1} of {ids.Length}{(ids.Length < Changes.Length ? " in the text" : "")}"
            : ReviewWords.Plural(Changes.Length, "change");
    }
}
