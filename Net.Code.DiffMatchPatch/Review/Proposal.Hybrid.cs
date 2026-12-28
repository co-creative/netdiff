using System.Globalization;

namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>
    /// The changes of a hybrid proposal that no claim explains, in base order: what the agent's text does that its
    /// account of its work does not say. A revision of a change without an intent (<see cref="Revise"/>) is listed too.
    /// Otherwise empty for proposals not made with <c>FromText</c>.
    /// </summary>
    public ImmutableArray<ProposedChange> Unclaimed => _details.Unclaimed.Select(GetChange).ToImmutableArray();

    /// <summary>
    /// The claims of a hybrid proposal that its target does not bear out, in input order: claims whose replacement
    /// the target does not contain, and claims that do not anchor in the base. Empty for proposals not made with <c>FromText</c>.
    /// </summary>
    public ImmutableArray<UnrealisedClaim> UnrealisedClaims => _details.UnrealisedClaims;

    /// <summary>
    /// Create a proposal from the full text an agent returned and the agent's claims about it. The base and the target
    /// are diffed at <see cref="HybridOptions.Granularity"/>, and each change of the diff becomes a pending change,
    /// <c>"c1"</c>, <c>"c2"</c>, ... in base order. Each claim is anchored in the base like an <see cref="AgentEdit"/>;
    /// at each of its places, the claim is realised when the target holds its <see cref="AgentEdit.Replace"/> where
    /// <see cref="AgentEdit.Find"/> maps to, and then the changes that overlap or touch the place and lie inside that
    /// text belong to the claim's intent. Changes no claim explains have no intent and are listed in
    /// <see cref="Unclaimed"/>; claims that are not realised at every place, or do not anchor, are listed in
    /// <see cref="UnrealisedClaims"/>. Accepting every change renders <paramref name="target"/>.
    /// </summary>
    /// <param name="baseText">The base text.</param>
    /// <param name="target">The text the agent returned.</param>
    /// <param name="intents">The intents; their ids are unique, and their <see cref="Intent.Requires"/> name intents of this list without a cycle.</param>
    /// <param name="claims">The agent's claims, as edits; their ids, where given, are unique. Ids <c>"e1"</c>, ... are given by input position.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="proposalOptions">The proposal options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The proposal.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="baseText"/>, <paramref name="target"/>, <paramref name="intents"/> or <paramref name="claims"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// An intent or claim is null; two intents or two claims have the same id; or an intent requires an unknown intent
    /// or the requirements form a cycle.
    /// </exception>
    public static Proposal FromText(string baseText, string target, IEnumerable<Intent> intents, IEnumerable<AgentEdit> claims, HybridOptions? options = null, ProposalOptions? proposalOptions = null)
    {
        if (baseText is null) throw new ArgumentNullException(nameof(baseText));
        return FromText(AttributedText.FromBase(baseText), target, intents, claims, options, proposalOptions);
    }

    /// <summary>
    /// Create a proposal from the full text an agent returned and the agent's claims about it, over an attributed base
    /// such as the result of an earlier round of review, as
    /// <see cref="FromText(string, string, IEnumerable{Intent}, IEnumerable{AgentEdit}, HybridOptions?, ProposalOptions?)"/>
    /// does over a string. When the proposal is rendered, the characters of the base keep their origins.
    /// </summary>
    /// <param name="baseText">The attributed base text.</param>
    /// <param name="target">The text the agent returned.</param>
    /// <param name="intents">The intents; their ids are unique, and their <see cref="Intent.Requires"/> name intents of this list without a cycle.</param>
    /// <param name="claims">The agent's claims, as edits; their ids, where given, are unique.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="proposalOptions">The proposal options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The proposal.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="baseText"/>, <paramref name="target"/>, <paramref name="intents"/> or <paramref name="claims"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// An intent or claim is null; two intents or two claims have the same id; or an intent requires an unknown intent
    /// or the requirements form a cycle.
    /// </exception>
    public static Proposal FromText(AttributedText baseText, string target, IEnumerable<Intent> intents, IEnumerable<AgentEdit> claims, HybridOptions? options = null, ProposalOptions? proposalOptions = null)
    {
        if (baseText is null) throw new ArgumentNullException(nameof(baseText));
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (intents is null) throw new ArgumentNullException(nameof(intents));
        if (claims is null) throw new ArgumentNullException(nameof(claims));
        var intentArray = ToIntentArray(intents);
        var claimList = WithIds(claims);
        options ??= new HybridOptions();

        var text = baseText.Text;
        var diff = Diff.Compute(text, target, new DiffOptions { Granularity = options.Granularity, Cleanup = options.Cleanup }).ToChangeSet();
        var edits = diff.Edits;
        var newStarts = new int[edits.Length];
        for (int i = 0, delta = 0; i < edits.Length; i++)
        {
            newStarts[i] = edits[i].Start + delta;
            delta += edits[i].NewText.Length - edits[i].Length;
        }

        var intentOf = new string?[edits.Length];
        var intentIds = new HashSet<string>(intentArray.Select(i => i.Id), StringComparer.Ordinal);
        var anchorer = new EditAnchorer(text, options.Anchoring);
        var unrealised = ImmutableArray.CreateBuilder<UnrealisedClaim>();
        foreach (var claim in claimList)
        {
            if (!intentIds.Contains(claim.IntentId))
            {
                unrealised.Add(new UnrealisedClaim(claim, UnrealisedClaimReason.NotAnchored, UnanchoredReason.UnknownIntent, []));
                continue;
            }
            var location = anchorer.Locate(claim);
            if (location.Failure is { } failure)
            {
                unrealised.Add(new UnrealisedClaim(claim, UnrealisedClaimReason.NotAnchored, failure, location.Candidates));
                continue;
            }
            var realised = true;
            foreach (var (place, _) in location.Chosen)
            {
                if (TargetRange(diff, newStarts, target, place.FindStart, place.FindEnd, claim.Replace) is not var (from, to))
                {
                    realised = false;
                    continue;
                }
                for (var e = 0; e < edits.Length; e++)
                {
                    var edit = edits[e];
                    if (edit.Start > place.FindEnd) break;
                    if (edit.End < place.FindStart || intentOf[e] is not null) continue;
                    if (newStarts[e] >= from && newStarts[e] + edit.NewText.Length <= to)
                        intentOf[e] = claim.IntentId;
                }
            }
            if (!realised)
                unrealised.Add(new UnrealisedClaim(claim, UnrealisedClaimReason.NotInTarget, null, []));
        }

        var changes = new List<ProposedChange>(edits.Length);
        var unclaimed = ImmutableArray.CreateBuilder<string>();
        for (var e = 0; e < edits.Length; e++)
        {
            var id = "c" + (e + 1).ToString(CultureInfo.InvariantCulture);
            changes.Add(new ProposedChange(id, intentOf[e], edits[e].Start, edits[e].Length, edits[e].NewText));
            if (intentOf[e] is null) unclaimed.Add(id);
        }

        var details = WithRegions(
            new ProposalDetails { Options = options.Anchoring, Unclaimed = unclaimed.ToImmutable(), UnrealisedClaims = unrealised.ToImmutable() },
            anchorer,
            intentArray);
        return Create(
            baseText,
            intentArray,
            changes,
            proposalOptions?.Id ?? Guid.NewGuid().ToString("N"),
            details,
            ImmutableDictionary.Create<string, ChangeDecision>(StringComparer.Ordinal));
    }

    /// <summary>
    /// The range of the target that holds <paramref name="replace"/> in place of the base range [start, end), or
    /// <see langword="null"/> when it does not: the mapped range (<see cref="ChangeSet.MapRange"/>), with or without the
    /// text the diff inserts exactly at its start and at its end.
    /// </summary>
    private static (int From, int To)? TargetRange(ChangeSet diff, int[] newStarts, string target, int start, int end, string replace)
    {
        var mapped = diff.MapRange(start, end - start);
        int insertedBefore = 0, insertedAfter = 0;
        for (var e = 0; e < diff.Edits.Length && diff.Edits[e].Start <= end; e++)
        {
            var edit = diff.Edits[e];
            if (edit.Length != 0) continue;
            if (edit.Start == start && newStarts[e] + edit.NewText.Length == mapped.Start) insertedBefore = edit.NewText.Length;
            if (edit.Start == end && newStarts[e] == mapped.Start + mapped.Length) insertedAfter = edit.NewText.Length;
        }
        foreach (var (before, after) in new[] { (0, 0), (insertedBefore, 0), (0, insertedAfter), (insertedBefore, insertedAfter) })
        {
            var from = mapped.Start - before;
            var to = mapped.Start + mapped.Length + after;
            if (target.AsSpan(from, to - from).SequenceEqual(replace.AsSpan()))
                return (from, to);
        }
        return null;
    }
}
