using System.Globalization;

namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>The agent edits that did not anchor, in input order.</summary>
    public ImmutableArray<UnanchoredEdit> UnanchoredEdits => _details.Unanchored;

    /// <summary>The region anchors of the intents' <see cref="Intent.Within"/> that did not anchor, in intent order.</summary>
    public ImmutableArray<UnanchoredRegion> UnanchoredRegions => _details.UnanchoredRegions;

    /// <summary>
    /// The regions of the base an intent claims: the anchored ranges of its <see cref="Intent.Within"/>, in base order.
    /// Empty when the intent claims none, or when none of its region anchors anchored.
    /// </summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <returns>The claimed regions.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    public ImmutableArray<TextRange> GetIntentRegions(string intentId)
    {
        IntentIndexOf(intentId);
        return _details.Regions.TryGetValue(intentId, out var regions) ? regions : [];
    }

    /// <summary>The edits that did not anchor and the changes that did not anchor exactly, with feedback for the agent.</summary>
    public AnchorReport AnchorReport
        => new(
            Base,
            Intents.Select(i => i.Id).ToImmutableArray(),
            _details.Options.MaxCandidates,
            _details.Unanchored,
            Changes.Where(c => c.Origin is { Method: not AnchorMethod.Exact }).ToImmutableArray());

    /// <summary>
    /// Replace unanchored edits with corrected edits of the same ids and anchor them by the rules of
    /// <see cref="FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/>, with the
    /// options this proposal was anchored with, against the changes the proposal already has. The changes and their
    /// decisions are kept; new changes get the next free ids <c>"c&lt;n&gt;"</c>, in base order. A corrected edit that
    /// still does not anchor stays in <see cref="UnanchoredEdits"/>, with its new reason, in the place of the old one.
    /// </summary>
    /// <param name="corrected">The corrected edits, each with the id of an unanchored edit.</param>
    /// <returns>The proposal with the corrected edits anchored.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="corrected"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// An edit is null, has no id, has the id of no unanchored edit, or has the same id as another corrected edit.
    /// </exception>
    public Proposal Reanchor(IEnumerable<AgentEdit> corrected)
    {
        if (corrected is null) throw new ArgumentNullException(nameof(corrected));
        var unanchoredIds = new HashSet<string>(_details.Unanchored.Select(u => u.Edit.Id!), StringComparer.Ordinal);
        var edits = new List<AgentEdit>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edit in corrected)
        {
            if (edit is null) throw new ArgumentException("The edits contain null.", nameof(corrected));
            if (edit.Id is null) throw new ArgumentException("A corrected edit must have the id of the edit it corrects.", nameof(corrected));
            if (!unanchoredIds.Contains(edit.Id)) throw new ArgumentException($"The proposal has no unanchored edit '{edit.Id}'.", nameof(corrected));
            if (!ids.Add(edit.Id)) throw new ArgumentException($"Two corrected edits have the id '{edit.Id}'.", nameof(corrected));
            edits.Add(edit);
        }

        var anchoring = new EditAnchoring(new EditAnchorer(Base, _details.Options), Intents.Select(i => i.Id), _proposed);
        foreach (var edit in edits)
            anchoring.Anchor(edit);
        var added = anchoring.Finish(new HashSet<string>(_proposed.Select(c => c.Id), StringComparer.Ordinal), out var stillUnanchored);

        var replacements = stillUnanchored.ToDictionary(u => u.Edit.Id!, StringComparer.Ordinal);
        var unanchored = _details.Unanchored
            .Where(u => !ids.Contains(u.Edit.Id!) || replacements.ContainsKey(u.Edit.Id!))
            .Select(u => replacements.TryGetValue(u.Edit.Id!, out var replacement) ? replacement : u)
            .ToImmutableArray();

        return Create(_attributedBase, Intents, _proposed.Concat(added), Id, _details with { Unanchored = unanchored }, _decisions);
    }

    /// <summary>
    /// Create a proposal from agent edits: anchor each edit in the base, in input order, by the anchoring ladder (exact,
    /// white-space-normalised, then fuzzy when <see cref="AnchorOptions.AllowFuzzy"/> is set), and make each anchored place one
    /// pending change of the edit's intent, narrowed to the part that differs, with an <see cref="AnchorOrigin"/>.
    /// An edit that does not anchor is listed in <see cref="UnanchoredEdits"/>; it never throws. Edits without an id get
    /// <c>"e1"</c>, <c>"e2"</c>, ... by input position, and changes get <c>"c1"</c>, <c>"c2"</c>, ... in base order.
    /// </summary>
    /// <param name="baseText">The base text.</param>
    /// <param name="intents">The intents; their ids are unique, and their <see cref="Intent.Requires"/> name intents of this list without a cycle.</param>
    /// <param name="edits">The edits; their ids, where given, are unique.</param>
    /// <param name="options">The anchoring options, or <see langword="null"/> for the defaults.</param>
    /// <param name="proposalOptions">The proposal options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The proposal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="baseText"/>, <paramref name="intents"/> or <paramref name="edits"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// An intent or edit is null; two intents or two edits have the same id; or an intent requires an unknown intent or
    /// the requirements form a cycle.
    /// </exception>
    public static Proposal FromEdits(string baseText, IEnumerable<Intent> intents, IEnumerable<AgentEdit> edits, AnchorOptions? options = null, ProposalOptions? proposalOptions = null)
    {
        if (baseText is null) throw new ArgumentNullException(nameof(baseText));
        return FromEdits(AttributedText.FromBase(baseText), intents, edits, options, proposalOptions);
    }

    /// <summary>
    /// Create a proposal from agent edits on an attributed base, such as the result of an earlier round of review, as
    /// <see cref="FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/> does
    /// on a string. When the proposal is rendered, the characters of the base keep their origins.
    /// </summary>
    /// <param name="baseText">The attributed base text.</param>
    /// <param name="intents">The intents; their ids are unique, and their <see cref="Intent.Requires"/> name intents of this list without a cycle.</param>
    /// <param name="edits">The edits; their ids, where given, are unique.</param>
    /// <param name="options">The anchoring options, or <see langword="null"/> for the defaults.</param>
    /// <param name="proposalOptions">The proposal options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The proposal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="baseText"/>, <paramref name="intents"/> or <paramref name="edits"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// An intent or edit is null; two intents or two edits have the same id; or an intent requires an unknown intent or
    /// the requirements form a cycle.
    /// </exception>
    public static Proposal FromEdits(AttributedText baseText, IEnumerable<Intent> intents, IEnumerable<AgentEdit> edits, AnchorOptions? options = null, ProposalOptions? proposalOptions = null)
    {
        if (baseText is null) throw new ArgumentNullException(nameof(baseText));
        if (intents is null) throw new ArgumentNullException(nameof(intents));
        if (edits is null) throw new ArgumentNullException(nameof(edits));
        var intentArray = ToIntentArray(intents);
        var editList = WithIds(edits);
        options ??= new AnchorOptions();

        var anchoring = new EditAnchoring(new EditAnchorer(baseText.Text, options), intentArray.Select(i => i.Id), []);
        foreach (var edit in editList)
            anchoring.Anchor(edit);
        var changes = anchoring.Finish(new HashSet<string>(StringComparer.Ordinal), out var unanchored);

        return Create(
            baseText,
            intentArray,
            changes,
            proposalOptions?.Id ?? Guid.NewGuid().ToString("N"),
            WithRegions(new ProposalDetails { Options = options, Unanchored = unanchored }, anchoring.Anchorer, intentArray),
            ImmutableDictionary.Create<string, ChangeDecision>(StringComparer.Ordinal));
    }

    private static List<AgentEdit> WithIds(IEnumerable<AgentEdit> edits)
    {
        var list = new List<AgentEdit>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edit in edits)
        {
            if (edit is null) throw new ArgumentException("The edits contain null.", nameof(edits));
            var withId = edit.Id is null ? edit with { Id = "e" + (list.Count + 1).ToString(CultureInfo.InvariantCulture) } : edit;
            if (!ids.Add(withId.Id!))
                throw new ArgumentException($"Two edits have the id '{withId.Id}'.", nameof(edits));
            list.Add(withId);
        }
        return list;
    }

    /// <summary>
    /// Anchor the <see cref="Intent.Within"/> regions of every intent: the ranges of <see cref="RegionAnchor.Find"/> by
    /// intent id, and the region anchors that did not anchor, in intent order.
    /// </summary>
    private static (ImmutableDictionary<string, ImmutableArray<TextRange>> Regions, ImmutableArray<UnanchoredRegion> Unanchored) AnchorRegions(
        EditAnchorer anchorer, IEnumerable<Intent> intents)
    {
        var regions = ImmutableDictionary.CreateBuilder<string, ImmutableArray<TextRange>>(StringComparer.Ordinal);
        var unanchored = ImmutableArray.CreateBuilder<UnanchoredRegion>();
        foreach (var intent in intents)
        {
            if (intent.Within.IsEmpty) continue;
            var ranges = new List<TextRange>();
            foreach (var region in intent.Within)
            {
                var edit = region.ToEdit(intent.Id);
                var (_, places) = anchorer.FindPlaces(edit);
                var reason = places.Count == 0 ? UnanchoredReason.NotFound
                    : region.Occurrence.Kind == OccurrenceKind.One && places.Count > 1 ? UnanchoredReason.Ambiguous
                    : region.Occurrence.Kind == OccurrenceKind.Nth && region.Occurrence.N > places.Count ? UnanchoredReason.OccurrenceOutOfRange
                    : (UnanchoredReason?)null;
                if (reason is { } failed)
                {
                    var candidates = failed == UnanchoredReason.NotFound && !anchorer.Options.AllowFuzzy
                        ? anchorer.FuzzyPlaces(edit).OrderBy(p => p.Score).ThenBy(p => p.MatchStart)
                        : (IEnumerable<AnchorPlace>)places;
                    unanchored.Add(new UnanchoredRegion(intent.Id, region, failed,
                        candidates.Take(anchorer.Options.MaxCandidates).Select(p => anchorer.Candidate(p, p.Score)).ToImmutableArray()));
                    continue;
                }
                var chosen = region.Occurrence.Kind switch
                {
                    OccurrenceKind.All => places,
                    OccurrenceKind.Nth => [places[region.Occurrence.N - 1]],
                    _ => places,
                };
                ranges.AddRange(chosen.Select(p => new TextRange(p.FindStart, p.FindEnd - p.FindStart)));
            }
            if (ranges.Count > 0)
                regions[intent.Id] = ranges.OrderBy(r => r.Start).ThenBy(r => r.Length).Distinct().ToImmutableArray();
        }
        return (regions.ToImmutable(), unanchored.ToImmutable());
    }

    /// <summary>
    /// Anchors edits one after the other against the changes already placed (the proposal's, for a re-anchoring) and
    /// collects the new changes and the edits that did not anchor.
    /// </summary>
    private sealed class EditAnchoring(EditAnchorer anchorer, IEnumerable<string> intentIds, IEnumerable<ProposedChange> existing)
    {
        private readonly HashSet<string> _intentIds = new(intentIds, StringComparer.Ordinal);

        public EditAnchorer Anchorer => anchorer;
        private readonly List<Slot> _slots = existing.Select(c => new Slot(c.Start, c.Length, c.ChoiceKey, null) { Id = c.Id }).ToList();
        private readonly List<(UnanchoredEdit Edit, Slot? Overlapped)> _unanchored = [];

        public void Anchor(AgentEdit edit)
        {
            if (!_intentIds.Contains(edit.IntentId))
            {
                Fail(edit, UnanchoredReason.UnknownIntent, []);
                return;
            }

            var (method, places) = anchorer.FindPlaces(edit);
            if (places.Count == 0)
            {
                var closest = anchorer.Options.AllowFuzzy ? places : anchorer.FuzzyPlaces(edit);
                Fail(edit, UnanchoredReason.NotFound, closest.OrderBy(p => p.Score).ThenBy(p => p.MatchStart).Select(p => anchorer.Candidate(p, p.Score)));
                return;
            }

            var chosen = new List<(AnchorPlace Place, int Number)>();
            switch (edit.Occurrence.Kind)
            {
                case OccurrenceKind.All:
                    chosen.AddRange(places.Select((p, i) => (p, i + 1)));
                    break;
                case OccurrenceKind.Nth when edit.Occurrence.N <= places.Count:
                    chosen.Add((places[edit.Occurrence.N - 1], edit.Occurrence.N));
                    break;
                case OccurrenceKind.Nth:
                    Fail(edit, UnanchoredReason.OccurrenceOutOfRange, places.Select(p => anchorer.Candidate(p, p.Score)));
                    return;
                default:
                    if (places.Count > 1)
                    {
                        Fail(edit, UnanchoredReason.Ambiguous, places.Select(p => anchorer.Candidate(p, p.Score)));
                        return;
                    }
                    chosen.Add((places[0], 1));
                    break;
            }

            var slots = new List<Slot>();
            foreach (var (place, number) in chosen)
            {
                var origin = new AnchorOrigin(edit, method, place.Score, place.MatchStart, place.MatchEnd - place.MatchStart, number);
                var slot = Narrow(anchorer.Base, place, edit, origin);
                if (slot is null) continue;
                var overlapped = _slots.FirstOrDefault(other =>
                    Overlaps(other.Start, other.Length, slot.Start, slot.Length) && (other.ChoiceKey is null || other.ChoiceKey != slot.ChoiceKey));
                if (overlapped is not null)
                {
                    Fail(edit, UnanchoredReason.Overlaps, [anchorer.Candidate(place, place.Score)], overlapped);
                    return;
                }
                slots.Add(slot);
            }
            _slots.AddRange(slots);
        }

        /// <summary>
        /// Give the new changes ids, <c>"c1"</c>, <c>"c2"</c>, ... in base order, skipping <paramref name="usedIds"/>, and
        /// drop a choice key that only one change has. Returns the new changes in base order.
        /// </summary>
        public List<ProposedChange> Finish(HashSet<string> usedIds, out ImmutableArray<UnanchoredEdit> unanchored)
        {
            var keyCounts = _slots.Where(s => s.ChoiceKey is not null).GroupBy(s => s.ChoiceKey!).ToDictionary(g => g.Key, g => g.Count());
            var added = _slots
                .Select((slot, order) => (slot, order))
                .Where(x => x.slot.Origin is not null)
                .OrderBy(x => x.slot.Start)
                .ThenBy(x => x.slot.Length == 0 ? 0 : 1)
                .ThenBy(x => x.order)
                .Select(x => x.slot)
                .ToList();
            var changes = new List<ProposedChange>(added.Count);
            var number = 0;
            foreach (var slot in added)
            {
                string id;
                do id = "c" + (++number).ToString(CultureInfo.InvariantCulture);
                while (!usedIds.Add(id));
                slot.Id = id;
                changes.Add(new ProposedChange(id, slot.Origin!.Edit.IntentId, slot.Start, slot.Length, slot.NewText!)
                {
                    Association = slot.Association,
                    ChoiceKey = slot.ChoiceKey is not null && keyCounts[slot.ChoiceKey] > 1 ? slot.ChoiceKey : null,
                    Origin = slot.Origin,
                });
            }
            unanchored = _unanchored
                .Select(x => x.Overlapped is null ? x.Edit : new UnanchoredEdit(x.Edit.Edit, x.Edit.Reason, x.Edit.Candidates, x.Overlapped.Id))
                .ToImmutableArray();
            return changes;
        }

        private void Fail(AgentEdit edit, UnanchoredReason reason, IEnumerable<AnchorCandidate> candidates, Slot? overlapped = null)
            => _unanchored.Add((new UnanchoredEdit(edit, reason, candidates.Take(anchorer.Options.MaxCandidates).ToImmutableArray()), overlapped));

        // The change for a place: Find's range replaced by Replace, without their common prefix and suffix; null when
        // the edit changes nothing there. An insertion is attached to the text before it when matched text precedes it.
        private static Slot? Narrow(string baseText, AnchorPlace place, AgentEdit edit, AnchorOrigin origin)
        {
            var matched = baseText.AsSpan(place.FindStart, place.FindEnd - place.FindStart);
            var replace = edit.Replace.AsSpan();
            var prefix = 0;
            while (prefix < matched.Length && prefix < replace.Length && matched[prefix] == replace[prefix])
                prefix++;
            var suffix = 0;
            while (suffix < matched.Length - prefix && suffix < replace.Length - prefix
                   && matched[matched.Length - 1 - suffix] == replace[replace.Length - 1 - suffix])
                suffix++;
            var start = place.FindStart + prefix;
            var length = matched.Length - prefix - suffix;
            var newText = edit.Replace.Substring(prefix, replace.Length - prefix - suffix);
            if (length == 0 && newText.Length == 0) return null;
            return new Slot(start, length, edit.ChoiceKey, origin)
            {
                NewText = newText,
                Association = start > place.MatchStart ? Association.Before : Association.After,
            };
        }
    }

    /// <summary>A range taken by a change: one of the proposal's, or a new one with its origin, which gets its id at the end.</summary>
    private sealed class Slot(int start, int length, string? choiceKey, AnchorOrigin? origin)
    {
        public int Start { get; } = start;

        public int Length { get; } = length;

        public string? ChoiceKey { get; } = choiceKey;

        public AnchorOrigin? Origin { get; } = origin;

        public string? NewText { get; init; }

        public Association Association { get; init; }

        public string? Id { get; set; }
    }
}
