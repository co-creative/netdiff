using System.Globalization;

namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>
    /// Merge another proposal over the same base into this one, for example the proposals of two agents. The result has
    /// this proposal's id and base, the intents and changes of both with their decisions, and the union of both briefs
    /// (an empty scope, the whole base, wins). A change of <paramref name="other"/> with the same range and replacement
    /// as a change of this proposal is left out and listed in <see cref="ProposalMergeResult.Duplicates"/>. Changes that
    /// overlap are put in one choice group: an existing group they belong to, or a new one with the key <c>"merge-1"</c>,
    /// <c>"merge-2"</c>, ...; the changes of such a group are decided afresh: accepted, modified and superseded ones become
    /// pending. A choice key of <paramref name="other"/> that this proposal also uses is renamed (<c>"key-2"</c>, ...),
    /// because the two groups are not alternatives to each other unless their changes overlap. Ids are never renamed: for
    /// the proposals of several agents, which number their changes and edits alike, give each its own prefix with
    /// <see cref="WithIdPrefix"/>. The requests for a revision of both are kept; one about a duplicate is about the change that
    /// was kept, while that is not decided.
    /// </summary>
    /// <param name="other">A proposal over the same base text.</param>
    /// <returns>The merged proposal and the duplicates.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The bases differ, or the proposals have a change id (other than of a duplicate), an intent id or the id of an
    /// unanchored edit in common.
    /// </exception>
    public ProposalMergeResult Merge(Proposal other)
    {
        if (other is null) throw new ArgumentNullException(nameof(other));
        if (other.BaseHash != BaseHash)
            throw new ArgumentException("The proposals have different base texts.", nameof(other));

        var mine = new Dictionary<(int, int, string), string>();
        foreach (var change in _proposed)
            mine.TryAdd((change.Start, change.Length, change.NewText), change.Id);
        var duplicateOf = new Dictionary<string, string>(StringComparer.Ordinal);
        var duplicates = ImmutableArray.CreateBuilder<ProposedChange>();
        var theirs = new List<ProposedChange>();
        for (var i = 0; i < other._proposed.Length; i++)
        {
            var change = other._proposed[i];
            if (mine.TryGetValue((change.Start, change.Length, change.NewText), out var same))
            {
                duplicates.Add(other.ChangeAt(i));
                duplicateOf.Add(change.Id, same);
            }
            else
                theirs.Add(change);
        }

        var changeIds = new HashSet<string>(_proposed.Select(c => c.Id), StringComparer.Ordinal);
        foreach (var change in theirs.Where(c => !changeIds.Add(c.Id)))
            throw new ArgumentException($"Both proposals have a change '{change.Id}'; give the ids of one their own prefix with WithIdPrefix.", nameof(other));
        var intentIds = new HashSet<string>(Intents.Select(i => i.Id), StringComparer.Ordinal);
        foreach (var intent in other.Intents.Where(i => !intentIds.Add(i.Id)))
            throw new ArgumentException($"Both proposals have an intent '{intent.Id}'; give the ids of one their own prefix with WithIdPrefix.", nameof(other));
        // Reanchor finds an unanchored edit by its id: with two of one id, correcting one would lose the other.
        var editIds = new HashSet<string>(_details.Unanchored.Select(u => u.Edit.Id!), StringComparer.Ordinal);
        foreach (var unanchored in other._details.Unanchored.Where(u => !editIds.Add(u.Edit.Id!)))
            throw new ArgumentException($"Both proposals have an unanchored edit '{unanchored.Edit.Id}'; give the ids of one their own prefix with WithIdPrefix.", nameof(other));

        // The other proposal's choice keys: renamed where this proposal uses the same key, dropped where a duplicate
        // left a group with one change.
        var usedKeys = new HashSet<string>(_proposed.Concat(other._proposed).Select(c => c.ChoiceKey).OfType<string>(), StringComparer.Ordinal);
        var myKeys = new HashSet<string>(_proposed.Select(c => c.ChoiceKey).OfType<string>(), StringComparer.Ordinal);
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        var keyCounts = theirs.Where(c => c.ChoiceKey is not null).GroupBy(c => c.ChoiceKey!).ToDictionary(g => g.Key, g => g.Count());
        theirs = theirs.Select(change =>
        {
            if (change.ChoiceKey is not { } key) return change;
            if (keyCounts[key] < 2) return change with { ChoiceKey = null };
            if (!myKeys.Contains(key)) return change;
            if (!renamed.TryGetValue(key, out var fresh))
            {
                var n = 2;
                do fresh = key + "-" + (n++).ToString(CultureInfo.InvariantCulture);
                while (!usedKeys.Add(fresh));
                renamed.Add(key, fresh);
            }
            return change with { ChoiceKey = fresh };
        }).ToList();

        var decisions = _decisions.ToBuilder();
        foreach (var change in theirs)
        {
            if (other._decisions.TryGetValue(change.Id, out var decision))
                decisions[change.Id] = decision;
        }

        var all = _proposed.Concat(theirs).ToList();
        GroupConflicts(all, _proposed.Length, decisions, usedKeys);

        var details = _details with
        {
            Brief = UniteBriefs(Brief, other.Brief),
            Unanchored = _details.Unanchored.AddRange(other._details.Unanchored.Select(u =>
                u.OverlapsChangeId is { } id && duplicateOf.TryGetValue(id, out var kept) ? new UnanchoredEdit(u.Edit, u.Reason, u.Candidates, kept) : u)),
            Regions = _details.Regions.SetItems(other._details.Regions),
            UnanchoredRegions = _details.UnanchoredRegions.AddRange(other._details.UnanchoredRegions),
            Unclaimed = _details.Unclaimed.AddRange(other._details.Unclaimed.Where(changeIds.Contains)),
            UnrealisedClaims = _details.UnrealisedClaims.AddRange(other._details.UnrealisedClaims),
            Requests = _details.Requests.AddRange(other._details.Requests.SelectMany(request => other.RequestAfterMerge(request, duplicateOf))),
            RetiredChanges = other._details.RetiredChanges.SetItems(_details.RetiredChanges).RemoveRange(changeIds),
        };
        var merged = Create(_attributedBase, Intents.AddRange(other.Intents), all, Id, details, decisions.ToImmutable()).WithoutSettledRequests();
        return new ProposalMergeResult(merged, duplicates.ToImmutable());
    }

    /// <summary>
    /// A request of this proposal when the changes in <paramref name="duplicateOf"/> were left out: about the changes that
    /// were kept instead, unless its intent has others left to decide.
    /// </summary>
    private IEnumerable<RevisionRequest> RequestAfterMerge(RevisionRequest request, Dictionary<string, string> duplicateOf)
    {
        var undecided = UndecidedChanges(request).Select(IdAt).ToList();
        return undecided.TrueForAll(duplicateOf.ContainsKey)
            ? undecided.Select(id => request with { IntentId = null, ChangeId = duplicateOf[id] })
            : [request];
    }

    /// <summary>
    /// The same proposal with <paramref name="prefix"/> before the ids of its intents, changes and edits (the unanchored
    /// ones, the claims, and the <see cref="ProposedChange.Origin"/> of the changes) and before its choice keys, wherever
    /// they occur. Proposals made from the answers of several agents have ids in common; with a prefix for each, they can
    /// be merged (<see cref="Merge"/>), and the feedback for the agents says whose edit it is about. The decisions, the
    /// <see cref="Id"/> of the proposal and the origins of the base are kept.
    /// </summary>
    /// <param name="prefix">The prefix, such as <c>"b-"</c>.</param>
    /// <returns>The proposal with the prefixed ids.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="prefix"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="prefix"/> is empty.</exception>
    public Proposal WithIdPrefix(string prefix)
    {
        if (prefix is null) throw new ArgumentNullException(nameof(prefix));
        if (prefix.Length == 0) throw new ArgumentException("The prefix must not be empty.", nameof(prefix));

        var intents = Intents
            .Select(intent => intent with { Id = prefix + intent.Id, Requires = intent.Requires.Select(id => prefix + id).ToImmutableArray() })
            .ToImmutableArray();
        var changes = _proposed.Select(change => change with
        {
            Id = prefix + change.Id,
            IntentId = Prefixed(change.IntentId),
            ChoiceKey = Prefixed(change.ChoiceKey),
            Origin = change.Origin is { } origin ? origin with { Edit = PrefixedEdit(origin.Edit) } : null,
        });
        var details = _details with
        {
            Unanchored = _details.Unanchored
                .Select(u => new UnanchoredEdit(PrefixedEdit(u.Edit), u.Reason, u.Candidates, Prefixed(u.OverlapsChangeId)))
                .ToImmutableArray(),
            Regions = _details.Regions.ToImmutableDictionary(pair => prefix + pair.Key, pair => pair.Value, StringComparer.Ordinal),
            UnanchoredRegions = _details.UnanchoredRegions
                .Select(u => new UnanchoredRegion(prefix + u.IntentId, u.Region, u.Reason, u.Candidates))
                .ToImmutableArray(),
            Unclaimed = _details.Unclaimed.Select(id => prefix + id).ToImmutableArray(),
            UnrealisedClaims = _details.UnrealisedClaims
                .Select(u => new UnrealisedClaim(PrefixedEdit(u.Claim), u.Reason, u.AnchorFailure, u.Candidates))
                .ToImmutableArray(),
            Requests = _details.Requests.Select(r => r with { IntentId = Prefixed(r.IntentId), ChangeId = Prefixed(r.ChangeId) }).ToImmutableArray(),
            RetiredChanges = _details.RetiredChanges.ToImmutableDictionary(pair => prefix + pair.Key, pair => Prefixed(pair.Value), StringComparer.Ordinal),
        };
        var decisions = _decisions.ToImmutableDictionary(pair => prefix + pair.Key, pair => pair.Value, StringComparer.Ordinal);
        return Create(_attributedBase, intents, changes, Id, details, decisions);

        string? Prefixed(string? id) => id is null ? null : prefix + id;

        AgentEdit PrefixedEdit(AgentEdit edit) => edit with { Id = prefix + edit.Id, IntentId = prefix + edit.IntentId, ChoiceKey = Prefixed(edit.ChoiceKey) };
    }

    /// <summary>
    /// Put the changes of this proposal (the first <paramref name="mineCount"/>) and of the other that overlap into choice
    /// groups, joining the groups they are already in, and decide those groups afresh.
    /// </summary>
    private static void GroupConflicts(List<ProposedChange> all, int mineCount, ImmutableDictionary<string, ChangeDecision>.Builder decisions, HashSet<string> usedKeys)
    {
        var parent = Enumerable.Range(0, all.Count).ToArray();
        var conflicted = new bool[all.Count];

        int Find(int x)
        {
            while (parent[x] != x) x = parent[x] = parent[parent[x]];
            return x;
        }

        void Union(int x, int y) => parent[Find(x)] = Find(y);

        bool Placed(int i)
            => all[i].StaleRange is null && !(decisions.TryGetValue(all[i].Id, out var d) && d.State is ChangeState.Stale or ChangeState.AlreadyApplied);

        // Changes of one choice group stay together.
        var firstWithKey = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].ChoiceKey is not { } key) continue;
            if (firstWithKey.TryGetValue(key, out var first)) Union(i, first);
            else firstWithKey.Add(key, i);
        }

        // A sweep in base order finds the overlapping changes of the two proposals.
        var order = Enumerable.Range(0, all.Count).Where(Placed)
            .OrderBy(i => all[i].Start).ThenBy(i => all[i].Length == 0 ? 0 : 1).ToList();
        var active = new List<int>();
        foreach (var i in order)
        {
            var change = all[i];
            active.RemoveAll(a => all[a].End < change.Start || (all[a].End == change.Start && all[a].Length > 0));
            foreach (var a in active)
            {
                var earlier = all[a];
                if ((a < mineCount) == (i < mineCount)) continue;
                if (!Overlaps(earlier.Start, earlier.Length, change.Start, change.Length)) continue;
                if (earlier.ChoiceKey is not null && earlier.ChoiceKey == change.ChoiceKey) continue;
                Union(a, i);
                conflicted[a] = conflicted[i] = true;
            }
            active.Add(i);
        }

        var components = Enumerable.Range(0, all.Count).GroupBy(Find).Where(g => g.Any(i => conflicted[i]));
        var merge = 0;
        foreach (var component in components)
        {
            var members = component.OrderBy(i => all[i].Start).ThenBy(i => i).ToList();
            var key = members.Select(i => all[i].ChoiceKey).FirstOrDefault(k => k is not null);
            if (key is null)
            {
                do key = "merge-" + (++merge).ToString(CultureInfo.InvariantCulture);
                while (!usedKeys.Add(key));
            }
            foreach (var i in members)
            {
                all[i] = all[i] with { ChoiceKey = key };
                if (decisions.TryGetValue(all[i].Id, out var decision) && decision.State is ChangeState.Accepted or ChangeState.Modified or ChangeState.Superseded)
                    decisions.Remove(all[i].Id);
            }
        }
    }

    private static Brief UniteBriefs(Brief first, Brief second)
    {
        if (first.IsEmpty) return second;
        if (second.IsEmpty) return first;
        return new Brief
        {
            Scope = first.Scope.IsEmpty || second.Scope.IsEmpty ? [] : first.Scope.Concat(second.Scope).Distinct().ToImmutableArray(),
            Protect = first.Protect.Concat(second.Protect).Distinct().ToImmutableArray(),
            Preserve = first.Preserve.Concat(second.Preserve).Distinct().ToImmutableArray(),
            Invariants = first.Invariants.Concat(second.Invariants).Distinct().ToImmutableArray(),
        };
    }
}
