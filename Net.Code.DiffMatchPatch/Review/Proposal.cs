using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// An immutable set of proposed changes over a base text: the changes, the intents they belong to, the choice groups of
/// alternatives, and the decisions made on them. Every decision returns a new proposal and leaves this one unchanged.
/// Changes are ordered by <see cref="ProposedChange.Start"/> (an insertion before a non-empty change at the same start) and
/// never overlap, except changes of one choice group.
/// Two proposals are equal when their ids, bases (with the origins of their characters), intents and changes (with their states) are equal.
/// </summary>
[Experimental("DMP0001")]
public sealed partial record Proposal
{
    // The changes as proposed, all Pending, in base order; the decisions are kept apart, keyed by change id, so that a
    // decision does not copy the change list. Changes combines the two, once, when it is first read.
    private readonly ImmutableArray<ProposedChange> _proposed;
    private readonly ImmutableDictionary<string, ChangeDecision> _decisions;
    private readonly ProposalIndex _index;
    // The base with the origins of its characters: from an earlier round, or one base span for a string base.
    private readonly AttributedText _attributedBase;
    private readonly Lazy<ImmutableArray<ProposedChange>> _changes;
    private readonly ProposalDetails _details;
    // The line starts of the base, built on first use by the review.
    private int[]? _lineStarts;

    private Proposal(
        string id,
        AttributedText attributedBase,
        string baseHash,
        ImmutableArray<Intent> intents,
        ImmutableArray<ProposedChange> proposed,
        ImmutableArray<ChoiceGroup> choiceGroups,
        ProposalIndex index,
        ImmutableDictionary<string, ChangeDecision> decisions,
        ProposalDetails details)
    {
        Id = id;
        _attributedBase = attributedBase;
        Base = attributedBase.Text;
        BaseHash = baseHash;
        Intents = intents;
        ChoiceGroups = choiceGroups;
        _proposed = proposed;
        _index = index;
        _decisions = decisions;
        _details = details;
        _changes = new Lazy<ImmutableArray<ProposedChange>>(BuildChanges);
    }

    /// <summary>The id of the proposal.</summary>
    public string Id { get; }

    /// <summary>The base text the changes apply to.</summary>
    public string Base { get; }

    /// <summary>The SHA-256 hash of the UTF-8 bytes of <see cref="Base"/>, in lowercase hexadecimal.</summary>
    public string BaseHash { get; }

    /// <summary>The intents, in the order they were given.</summary>
    public ImmutableArray<Intent> Intents { get; }

    /// <summary>The changes with their states, in base order.</summary>
    public ImmutableArray<ProposedChange> Changes => _changes.Value;

    /// <summary>The choice groups, in the base order of their first change.</summary>
    public ImmutableArray<ChoiceGroup> ChoiceGroups { get; }

    /// <summary>
    /// Create a proposal from changes that are already placed in the base. Every change is <see cref="ChangeState.Pending"/>;
    /// the state, proposed text and decision metadata of the given changes are ignored. Every character of the base has
    /// <see cref="BaseOrigin"/> when the proposal is rendered.
    /// </summary>
    /// <param name="baseText">The base text.</param>
    /// <param name="intents">The intents; their ids are unique, and their <see cref="Intent.Requires"/> name intents of this list without a cycle.</param>
    /// <param name="changes">The changes, in any order; their ids are unique, and their intent ids name intents of <paramref name="intents"/> or are <see langword="null"/>.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The proposal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="baseText"/>, <paramref name="intents"/> or <paramref name="changes"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// An intent or change is null; two intents or two changes have the same id; a change names an unknown intent or
    /// falls outside the base; an intent requires an unknown intent or the requirements form a cycle; two changes
    /// overlap without a common choice key, or two insertions at one offset have none; or a choice key has only one change.
    /// </exception>
    public static Proposal FromChanges(string baseText, IEnumerable<Intent> intents, IEnumerable<ProposedChange> changes, ProposalOptions? options = null)
    {
        if (baseText is null) throw new ArgumentNullException(nameof(baseText));
        return Create(AttributedText.FromBase(baseText), intents, changes, options);
    }

    /// <summary>
    /// Create a proposal from changes that are already placed in an attributed base, such as the result of an earlier
    /// round of review. Every change is <see cref="ChangeState.Pending"/>; the state, proposed text and decision metadata of
    /// the given changes are ignored. When the proposal is rendered, the characters of the base keep their origins.
    /// </summary>
    /// <param name="baseText">The attributed base text.</param>
    /// <param name="intents">The intents; their ids are unique, and their <see cref="Intent.Requires"/> name intents of this list without a cycle.</param>
    /// <param name="changes">The changes, in any order; their ids are unique, and their intent ids name intents of <paramref name="intents"/> or are <see langword="null"/>.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The proposal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="baseText"/>, <paramref name="intents"/> or <paramref name="changes"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// An intent or change is null; two intents or two changes have the same id; a change names an unknown intent or
    /// falls outside the base; an intent requires an unknown intent or the requirements form a cycle; two changes
    /// overlap without a common choice key, or two insertions at one offset have none; or a choice key has only one change.
    /// </exception>
    public static Proposal FromChanges(AttributedText baseText, IEnumerable<Intent> intents, IEnumerable<ProposedChange> changes, ProposalOptions? options = null)
    {
        if (baseText is null) throw new ArgumentNullException(nameof(baseText));
        return Create(baseText, intents, changes, options);
    }

    private static Proposal Create(AttributedText attributedBase, IEnumerable<Intent> intents, IEnumerable<ProposedChange> changes, ProposalOptions? options)
    {
        if (intents is null) throw new ArgumentNullException(nameof(intents));
        if (changes is null) throw new ArgumentNullException(nameof(changes));
        var intentArray = ToIntentArray(intents);
        var anchorOptions = new AnchorOptions();
        var details = WithRegions(new ProposalDetails { Options = anchorOptions }, new EditAnchorer(attributedBase.Text, anchorOptions), intentArray);
        // Only a rebase makes a change stale; a change given by the application starts afresh.
        var fresh = changes.Select(c => c?.StaleRange is null ? c : c with { StaleRange = null });
        return Create(attributedBase, intentArray, fresh!, options?.Id ?? Guid.NewGuid().ToString("N"), details, ImmutableDictionary.Create<string, ChangeDecision>(StringComparer.Ordinal));
    }

    private static ProposalDetails WithRegions(ProposalDetails details, EditAnchorer anchorer, IEnumerable<Intent> intents)
    {
        var (regions, unanchored) = AnchorRegions(anchorer, intents);
        return details with { Regions = regions, UnanchoredRegions = unanchored };
    }

    private static ImmutableArray<Intent> ToIntentArray(IEnumerable<Intent> intents)
    {
        var intentArray = intents.ToImmutableArray();
        if (intentArray.Any(intent => intent is null))
            throw new ArgumentException("The intents contain null.", nameof(intents));
        return intentArray;
    }

    private static Proposal Create(
        AttributedText attributedBase,
        ImmutableArray<Intent> intentArray,
        IEnumerable<ProposedChange> changes,
        string id,
        ProposalDetails details,
        ImmutableDictionary<string, ChangeDecision> decisions)
    {
        var baseText = attributedBase.Text;

        var proposed = new List<ProposedChange>();
        foreach (var change in changes)
        {
            if (change is null) throw new ArgumentException("The changes contain null.", nameof(changes));
            if ((long)change.Start + change.Length > baseText.Length)
                throw new ArgumentException($"The change '{change.Id}' falls outside the base of length {baseText.Length}.", nameof(changes));
            proposed.Add(change.State == ChangeState.Pending && change.ProposedText is null && change.Decision is null
                ? change
                : change with { State = ChangeState.Pending, ProposedText = null, Decision = null });
        }

        // By start, an insertion before a non-empty change at the same start, otherwise in the given order.
        var sorted = proposed
            .Select((change, index) => (change, index))
            .OrderBy(x => x.change.Start)
            .ThenBy(x => x.change.Length == 0 ? 0 : 1)
            .ThenBy(x => x.index)
            .Select(x => x.change)
            .ToImmutableArray();

        CheckOverlaps(sorted, decisions);
        var index = ProposalIndex.Create(intentArray, sorted);
        var choiceGroups = index.GroupChanges
            .Select(members => new ChoiceGroup(sorted[members[0]].ChoiceKey!, members.Select(i => sorted[i].Id).ToImmutableArray()))
            .ToImmutableArray();

        return new Proposal(id, attributedBase, ComputeBaseHash(baseText), intentArray, sorted, choiceGroups, index, decisions, details);
    }

    /// <summary>A proposal from its stored parts, checked as <see cref="Create(AttributedText, ImmutableArray{Intent}, IEnumerable{ProposedChange}, string, ProposalDetails, ImmutableDictionary{string, ChangeDecision})"/> checks them.</summary>
    internal static Proposal Restore(
        AttributedText attributedBase,
        ImmutableArray<Intent> intents,
        IEnumerable<ProposedChange> changes,
        string id,
        ProposalDetails details,
        ImmutableDictionary<string, ChangeDecision> decisions)
        => Create(attributedBase, intents, changes, id, details, decisions);

    internal ProposalDetails Details => _details;

    internal AttributedText AttributedBase => _attributedBase;

    /// <summary>Get a change with its state.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <returns>The change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    public ProposedChange GetChange(string changeId) => ChangeAt(ChangeIndexOf(changeId));

    /// <summary>Get an intent.</summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <returns>The intent.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    public Intent GetIntent(string intentId) => Intents[IntentIndexOf(intentId)];

    /// <summary>
    /// Whether <paramref name="other"/> has the same id, base (with the same origins), intents, changes (with the same
    /// states), unanchored edits and requests for a revision.
    /// </summary>
    /// <param name="other">The proposal to compare with.</param>
    public bool Equals(Proposal? other)
        => other is not null
            && (ReferenceEquals(this, other)
                || (Id == other.Id
                    && _attributedBase.Equals(other._attributedBase)
                    && Intents.SequenceEqual(other.Intents)
                    && Changes.SequenceEqual(other.Changes)
                    && _details.Equals(other._details)));

    /// <summary>A hash code computed from the id, the base and the number of changes.</summary>
    public override int GetHashCode() => HashCode.Combine(Id, Base, _proposed.Length);

    internal static string ComputeBaseHash(string text)
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
        var chars = new char[hash.Length * 2];
        for (var i = 0; i < hash.Length; i++)
        {
            chars[2 * i] = HexDigit(hash[i] >> 4);
            chars[2 * i + 1] = HexDigit(hash[i] & 0xF);
        }
        return new string(chars);

        static char HexDigit(int value) => (char)(value < 10 ? '0' + value : 'a' + value - 10);
    }

    private static void CheckOverlaps(ImmutableArray<ProposedChange> sorted, ImmutableDictionary<string, ChangeDecision> decisions)
    {
        // The changes that can still overlap the current one: those that end after its start, and insertions at its start.
        // Stale and already applied changes have no place in the base of their own and never render: they are left out.
        var active = new List<ProposedChange>();
        foreach (var change in sorted)
        {
            if (change.StaleRange is not null || (decisions.TryGetValue(change.Id, out var decision) && decision.State is ChangeState.Stale or ChangeState.AlreadyApplied))
                continue;
            active.RemoveAll(earlier => earlier.End < change.Start || (earlier.End == change.Start && earlier.Length > 0));
            foreach (var earlier in active)
            {
                if (Overlap(earlier, change) && (earlier.ChoiceKey is null || earlier.ChoiceKey != change.ChoiceKey))
                    throw new ArgumentException(
                        $"The changes '{earlier.Id}' and '{change.Id}' overlap; only changes with the same choice key may overlap.",
                        "changes");
            }
            active.Add(change);
        }

        // first.Start <= second.Start.
        static bool Overlap(ProposedChange first, ProposedChange second) => Overlaps(first.Start, first.Length, second.Start, second.Length);
    }

    /// <summary>
    /// Whether two changes overlap: a non-empty change overlaps what starts inside it, and an insertion overlaps an
    /// insertion at the same offset and a non-empty change it falls strictly inside. Insertions at either end of a non-empty
    /// change, and changes that only touch, do not overlap.
    /// </summary>
    internal static bool Overlaps(int start1, int length1, int start2, int length2)
    {
        if (start2 < start1 || (start2 == start1 && length2 == 0 && length1 > 0))
            (start1, length1, start2, length2) = (start2, length2, start1, length1);
        return length1 == 0
            ? length2 == 0 && start2 == start1
            : length2 == 0 ? start1 < start2 && start2 < start1 + length1 : start2 < start1 + length1;
    }

    private int ChangeIndexOf(string changeId)
    {
        if (changeId is null) throw new ArgumentNullException(nameof(changeId));
        return _index.ChangeIndex.TryGetValue(changeId, out var index)
            ? index
            : throw new ArgumentException($"The proposal has no change '{changeId}'.", nameof(changeId));
    }

    private int IntentIndexOf(string intentId)
    {
        if (intentId is null) throw new ArgumentNullException(nameof(intentId));
        return _index.IntentIndex.TryGetValue(intentId, out var index)
            ? index
            : throw new ArgumentException($"The proposal has no intent '{intentId}'.", nameof(intentId));
    }

    private ProposedChange ChangeAt(int index)
    {
        var proposed = _proposed[index];
        if (!_decisions.TryGetValue(proposed.Id, out var decision)) return proposed;
        return proposed with
        {
            State = decision.State,
            NewText = decision.State == ChangeState.Modified ? decision.NewText! : proposed.NewText,
            ProposedText = decision.State == ChangeState.Modified ? proposed.NewText : null,
            Decision = decision.Metadata,
        };
    }

    private ImmutableArray<ProposedChange> BuildChanges()
    {
        if (_decisions.IsEmpty) return _proposed;
        var builder = ImmutableArray.CreateBuilder<ProposedChange>(_proposed.Length);
        for (var i = 0; i < _proposed.Length; i++)
            builder.Add(ChangeAt(i));
        return builder.MoveToImmutable();
    }
}
