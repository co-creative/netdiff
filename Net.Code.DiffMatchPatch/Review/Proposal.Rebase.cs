namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    private static readonly ExternalOrigin External = new();

    /// <summary>
    /// Rebase the proposal onto a new version of its base: compute the base's own changes with a diff
    /// (<see cref="RebaseOptions.Granularity"/>, semantic cleanup, no time limit) and map every change through them, as
    /// <see cref="Rebase(string, ChangeSet, RebaseOptions?, CancellationToken)"/> does.
    /// </summary>
    /// <param name="newBase">The new base text.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">A token to cancel the rebase.</param>
    /// <returns>The rebased proposal and what happened to each change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="newBase"/> is null.</exception>
    /// <exception cref="OperationCanceledException">The rebase was cancelled.</exception>
    public RebaseResult Rebase(string newBase, RebaseOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (newBase is null) throw new ArgumentNullException(nameof(newBase));
        options ??= new RebaseOptions();
        cancellationToken.ThrowIfCancellationRequested();
        var baseChanges = Diff.Compute(Base, newBase, new DiffOptions { Granularity = options.Granularity, Cleanup = DiffCleanup.Semantic }, cancellationToken)
            .ToChangeSet();
        return RebaseOn(newBase, baseChanges, options, cancellationToken);
    }

    /// <summary>
    /// Rebase the proposal onto a new version of its base, given the base's own changes (for example from the editor,
    /// which knows them exactly). Each change is mapped, as an edit of its own, through the base's changes with
    /// <see cref="ChangeSet.MapThrough"/> (the old base as <see cref="MapThroughOptions.BaseText"/>, its own
    /// <see cref="ProposedChange.Association"/>):
    /// <list type="bullet">
    /// <item><description><see cref="ChangeRebaseOutcome.Mapped"/>: it moves and keeps its state and decision.</description></item>
    /// <item><description><see cref="ChangeRebaseOutcome.AlreadyApplied"/>: the base's changes produce the same text; its state becomes <see cref="ChangeState.AlreadyApplied"/>.</description></item>
    /// <item><description><see cref="ChangeRebaseOutcome.Reanchored"/>: it conflicts, came from an agent edit, and the edit is found exactly once in the new base (with the anchoring options of the proposal); it is narrowed again there and becomes <see cref="ChangeState.Pending"/>.</description></item>
    /// <item><description><see cref="ChangeRebaseOutcome.Stale"/>: otherwise; its state becomes <see cref="ChangeState.Stale"/>, with its old range in <see cref="ProposedChange.StaleRange"/>.</description></item>
    /// </list>
    /// A change already stale is anchored again or stays stale; a change already applied stays so. The ranges of the brief
    /// and the intents' regions are mapped with <see cref="ChangeSet.MapRange"/> (a modified range grows to cover the
    /// new text, a deleted one is removed, except the last range of a scope, which stays as an empty range); unanchored
    /// edits and regions are anchored again in the new base. An attributed base keeps its origins, and text the base's
    /// changes inserted has <see cref="ExternalOrigin"/>; a plain base stays plain. The requests for a revision stay, those
    /// about a stale change too: the agent's answer replaces it. A request about changes that are all applied goes.
    /// </summary>
    /// <param name="newBase">The new base text.</param>
    /// <param name="baseChanges">The changes from <see cref="Base"/> to <paramref name="newBase"/>.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults; <see cref="RebaseOptions.Granularity"/> is not used.</param>
    /// <param name="cancellationToken">A token to cancel the rebase.</param>
    /// <returns>The rebased proposal and what happened to each change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="newBase"/> or <paramref name="baseChanges"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="baseChanges"/> applied to <see cref="Base"/> does not give <paramref name="newBase"/>.</exception>
    /// <exception cref="OperationCanceledException">The rebase was cancelled.</exception>
    public RebaseResult Rebase(string newBase, ChangeSet baseChanges, RebaseOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (newBase is null) throw new ArgumentNullException(nameof(newBase));
        if (baseChanges is null) throw new ArgumentNullException(nameof(baseChanges));
        if (baseChanges.BaseLength != Base.Length || baseChanges.NewLength != newBase.Length || baseChanges.Apply(Base) != newBase)
            throw new ArgumentException("The change set applied to the base does not give the new base.", nameof(baseChanges));
        cancellationToken.ThrowIfCancellationRequested();
        return RebaseOn(newBase, baseChanges, options ?? new RebaseOptions(), cancellationToken);
    }

    private RebaseResult RebaseOn(string newBase, ChangeSet baseChanges, RebaseOptions options, CancellationToken cancellationToken)
    {
        var changes = Changes;
        var decisions = _decisions.ToBuilder();
        var moved = new ProposedChange[_proposed.Length];
        var outcomes = new ChangeRebase[_proposed.Length];
        var conflicts = new List<int>();
        var mapOptions = new MapThroughOptions { BaseText = Base, AdjacentEditsConflict = options.AdjacentEditsConflict };

        for (var i = 0; i < _proposed.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var proposed = _proposed[i];
            var current = changes[i];
            if (current.State == ChangeState.Stale || proposed.StaleRange is not null)
            {
                conflicts.Add(i);
                continue;
            }
            if (current.State == ChangeState.AlreadyApplied)
            {
                moved[i] = MoveTo(proposed, baseChanges.MapRange(proposed.Start, proposed.Length, proposed.Association));
                outcomes[i] = new ChangeRebase(proposed.Id, ChangeRebaseOutcome.AlreadyApplied);
                continue;
            }
            if (current.Length == 0 && current.NewText.Length == 0)
            {
                // An insertion of nothing (a modified insertion, emptied) changes nothing: it only moves.
                moved[i] = proposed with { Start = baseChanges.MapPosition(proposed.Start, proposed.Association).Position };
                outcomes[i] = new ChangeRebase(proposed.Id, ChangeRebaseOutcome.Mapped);
                continue;
            }

            var edit = new TextEdit(current.Start, current.Length, current.NewText);
            var mapping = ChangeSet.Create(Base.Length, [edit]).MapThrough(baseChanges, mapOptions with { InsertionAssociation = proposed.Association })[0];
            switch (mapping.Outcome)
            {
                case EditMappingOutcome.Mapped:
                    var mapped = mapping.MappedEdit!.Value;
                    moved[i] = proposed with { Start = mapped.Start, Length = mapped.Length };
                    outcomes[i] = new ChangeRebase(proposed.Id, ChangeRebaseOutcome.Mapped);
                    break;
                case EditMappingOutcome.AlreadyApplied:
                    moved[i] = MoveTo(proposed, baseChanges.MapRange(proposed.Start, proposed.Length, proposed.Association));
                    decisions[proposed.Id] = new ChangeDecision(ChangeState.AlreadyApplied, null, null);
                    outcomes[i] = new ChangeRebase(proposed.Id, ChangeRebaseOutcome.AlreadyApplied);
                    break;
                default:
                    conflicts.Add(i);
                    break;
            }
        }

        // The places taken in the new base, for re-anchored changes not to overlap them.
        var taken = moved.Where(c => c is not null && !(decisions.TryGetValue(c.Id, out var d) && d.State == ChangeState.AlreadyApplied)).ToList();
        var anchorer = new EditAnchorer(newBase, _details.Options);
        foreach (var i in conflicts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var proposed = _proposed[i];
            if (options.Reanchor && proposed.Origin is { } origin && ReanchorChange(proposed, origin, anchorer, taken) is { } reanchored)
            {
                moved[i] = reanchored.Change;
                taken.Add(reanchored.Change);
                decisions.Remove(proposed.Id);
                outcomes[i] = new ChangeRebase(proposed.Id, ChangeRebaseOutcome.Reanchored, reanchored.Method);
                continue;
            }
            moved[i] = MoveTo(proposed, baseChanges.MapRange(proposed.Start, proposed.Length, proposed.Association)) with
            {
                StaleRange = proposed.StaleRange ?? new TextRange(proposed.Start, proposed.Length),
            };
            if (changes[i].State != ChangeState.Rejected)
                decisions[proposed.Id] = new ChangeDecision(ChangeState.Stale, null, null);
            outcomes[i] = new ChangeRebase(proposed.Id, ChangeRebaseOutcome.Stale);
        }

        var removed = new List<TextRange>();
        var brief = Brief.IsEmpty
            ? Brief
            : Brief with
            {
                Scope = MapRanges(baseChanges, Brief.Scope, removed, keepLast: true),
                Protect = MapRanges(baseChanges, Brief.Protect, removed, keepLast: false),
            };

        var regions = ImmutableDictionary.CreateBuilder<string, ImmutableArray<TextRange>>(StringComparer.Ordinal);
        foreach (var pair in _details.Regions)
        {
            var mappedRegions = MapRanges(baseChanges, pair.Value, [], keepLast: false);
            if (!mappedRegions.IsEmpty) regions[pair.Key] = mappedRegions;
        }
        var unanchoredRegions = ImmutableArray.CreateBuilder<UnanchoredRegion>();
        foreach (var region in _details.UnanchoredRegions)
        {
            var location = anchorer.Locate(region.Region.ToEdit(region.IntentId));
            if (location.Failure is { } failure)
            {
                unanchoredRegions.Add(new UnanchoredRegion(region.IntentId, region.Region, failure, location.Candidates));
                continue;
            }
            var found = location.Chosen.Select(x => new TextRange(x.Place.FindStart, x.Place.FindEnd - x.Place.FindStart));
            regions[region.IntentId] = (regions.TryGetValue(region.IntentId, out var existing) ? existing : [])
                .Concat(found).OrderBy(r => r.Start).ThenBy(r => r.Length).Distinct().ToImmutableArray();
        }

        var retry = new EditAnchoring(anchorer, Intents.Select(intent => intent.Id), taken, _details.RetiredChanges);
        foreach (var unanchored in _details.Unanchored)
            retry.Anchor(unanchored.Edit);
        var added = retry.Finish(UsedChangeIds(_details.RetiredChanges), out var stillUnanchored);

        var details = _details with
        {
            Brief = brief,
            Regions = regions.ToImmutable(),
            UnanchoredRegions = unanchoredRegions.ToImmutable(),
            Unanchored = stillUnanchored,
            Unclaimed = _details.Unclaimed.AddRange(WithoutIntent(added)),
        };
        var proposal = Create(RebaseBase(newBase, baseChanges), Intents, moved.Concat(added), Id, details, decisions.ToImmutable()).WithoutSettledRequests();
        return new RebaseResult(proposal, outcomes.ToImmutableArray(), removed.ToImmutableArray());
    }

    private static ProposedChange MoveTo(ProposedChange change, MappedRange range)
        => change with { Start = range.Start, Length = range.Length };

    /// <summary>
    /// Anchor the edit a conflicting change came from in the new base: when its text is found exactly once and the
    /// narrowed change does not overlap a change already placed, the change at its new place, pending, with a new origin.
    /// </summary>
    private static (ProposedChange Change, AnchorMethod Method)? ReanchorChange(ProposedChange change, AnchorOrigin origin, EditAnchorer anchorer, List<ProposedChange> taken)
    {
        var (method, places) = anchorer.FindPlaces(origin.Edit);
        if (places.Count != 1) return null;
        var place = places[0];
        var newOrigin = new AnchorOrigin(origin.Edit, method, place.Score, place.MatchStart, place.MatchEnd - place.MatchStart, 1);
        var slot = EditAnchoring.Narrow(anchorer, place, origin.Edit, newOrigin);
        if (slot is null) return null;
        if (taken.Any(other => Overlaps(other.Start, other.Length, slot.Start, slot.Length) && (other.ChoiceKey is null || other.ChoiceKey != change.ChoiceKey)))
            return null;
        return (change with
        {
            Start = slot.Start,
            Length = slot.Length,
            NewText = slot.NewText!,
            Association = slot.Association,
            Origin = newOrigin,
            StaleRange = null,
        }, method);
    }

    private static ImmutableArray<TextRange> MapRanges(ChangeSet baseChanges, ImmutableArray<TextRange> ranges, List<TextRange> removed, bool keepLast)
    {
        if (ranges.IsEmpty) return ranges;
        var result = ImmutableArray.CreateBuilder<TextRange>(ranges.Length);
        TextRange? lastDeleted = null;
        foreach (var range in ranges)
        {
            var mapped = baseChanges.MapRange(range.Start, range.Length);
            if (mapped.Kind == MappedRangeKind.Deleted)
            {
                removed.Add(range);
                lastDeleted = new TextRange(mapped.Start, 0);
                continue;
            }
            result.Add(new TextRange(mapped.Start, mapped.Length));
        }
        // An empty scope means the whole base: a scope whose ranges were all deleted keeps one empty range instead.
        if (keepLast && result.Count == 0 && lastDeleted is { } empty)
        {
            removed.RemoveAt(removed.Count - 1);
            result.Add(empty);
        }
        return result.ToImmutable();
    }

    /// <summary>
    /// The new base, attributed: a plain base stays plain; an attributed one keeps the origins of the text that stays,
    /// and the base's changes insert text with <see cref="ExternalOrigin"/>.
    /// </summary>
    private AttributedText RebaseBase(string newBase, ChangeSet baseChanges)
    {
        if (_attributedBase.Equals(AttributedText.FromBase(Base)))
            return AttributedText.FromBase(newBase);
        var builder = new AttributedTextBuilder(_attributedBase, newBase.Length, _attributedBase.Spans.Length + 2 * baseChanges.Edits.Length);
        var position = 0;
        foreach (var edit in baseChanges.Edits)
        {
            builder.AppendBase(position, edit.Start - position);
            builder.Append(edit.NewText, External);
            position = edit.End;
        }
        builder.AppendBase(position, Base.Length - position);
        return builder.ToAttributedText();
    }
}
