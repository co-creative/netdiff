using System.Globalization;

namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>The person's brief: the rules <see cref="Review"/> checks; <see cref="Brief.Empty"/> by default.</summary>
    public Brief Brief => _details.Brief;

    /// <summary>Set the person's brief.</summary>
    /// <param name="brief">The brief; its ranges lie inside the base.</param>
    /// <returns>The proposal with the brief.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="brief"/> is null.</exception>
    /// <exception cref="ArgumentException">A range of the brief ends after the base.</exception>
    public Proposal WithBrief(Brief brief)
    {
        if (brief is null) throw new ArgumentNullException(nameof(brief));
        foreach (var range in brief.Scope.Concat(brief.Protect))
        {
            if (range.End > Base.Length)
                throw new ArgumentException($"The range ({range.Start}, {range.Length}) of the brief ends after the base of length {Base.Length}.", nameof(brief));
        }
        return WithDetails(_details with { Brief = brief });
    }

    /// <summary>
    /// Check the changes under review (pending, accepted and modified) against the brief, and list what needs the
    /// reviewer's attention first (see <see cref="ReviewReport"/>). A rule that cannot be evaluated (a pattern that
    /// times out, an invariant that throws or names an unknown change) is reported as <see cref="ViolationKind.CheckFailed"/>
    /// and does not stop the other checks.
    /// </summary>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The review report.</returns>
    public ReviewReport Review(BriefOptions? options = null)
    {
        options ??= new BriefOptions();
        var changes = Changes;
        var underReview = changes.Where(IsUnderReview).ToImmutableArray();
        var brief = Brief;
        AttributedText? preview = null;
        AttributedText Preview() => preview ??= Render(PendingPolicy.AsProposed);

        var violations = new List<Violation>();
        if (!brief.Scope.IsEmpty)
        {
            foreach (var change in underReview.Where(c => !brief.Scope.Any(r => r.Contains(c.Start, c.Length))))
                violations.Add(new Violation(ViolationKind.OutOfScope, [change.Id], "scope", $"The change '{change.Id}' at {Position(change)} lies outside the scope of the brief."));
        }
        foreach (var change in underReview)
        {
            foreach (var range in brief.Protect.Where(r => Overlaps(r.Start, r.Length, change.Start, change.Length)))
                violations.Add(new Violation(ViolationKind.Protected, [change.Id], "protect", $"The change '{change.Id}' at {Position(change)} changes the protected text \"{Quote(range.Start, range.Length)}\"."));
        }
        foreach (var pattern in brief.Preserve)
            violations.AddRange(CheckPattern(pattern, underReview, Preview, options.RegexTimeout));
        if (!brief.Invariants.IsEmpty)
        {
            var context = new InvariantContext(this, underReview, Preview());
            foreach (var invariant in brief.Invariants)
                violations.AddRange(CheckInvariant(invariant, context));
        }
        var ordered = violations
            .Select((v, order) => (v, order))
            .OrderBy(x => x.v.ChangeIds.IsEmpty ? int.MaxValue : _index.ChangeIndex[x.v.ChangeIds[0]])
            .ThenBy(x => x.v.Kind)
            .ThenBy(x => x.order)
            .Select(x => x.v)
            .ToImmutableArray();

        var items = new List<ReviewItem>(ordered.Select(v => new ReviewItem((ReviewItemKind)v.Kind, v.ChangeIds, null, null, v.Message, v)));

        var unaccounted = new List<(int Index, ReviewItem Item)>();
        foreach (var id in _details.Unclaimed)
        {
            var c = _index.ChangeIndex[id];
            if (IsUnderReview(changes[c]))
                unaccounted.Add((c, new ReviewItem(ReviewItemKind.Unclaimed, [id], null, null, $"The change '{id}' at {Position(changes[c])} is in the agent's text, but none of its claims explains it.")));
        }
        foreach (var change in underReview)
        {
            if (change.IntentId is null || !_details.Regions.TryGetValue(change.IntentId, out var regions)) continue;
            if (!regions.Any(r => r.Contains(change.Start, change.Length)))
                unaccounted.Add((_index.ChangeIndex[change.Id], new ReviewItem(ReviewItemKind.OutsideIntentRegion, [change.Id], null, change.IntentId, $"The change '{change.Id}' at {Position(change)} lies outside the regions its intent '{change.IntentId}' claims.")));
        }
        items.AddRange(unaccounted.OrderBy(x => x.Index).ThenBy(x => x.Item.Kind).Select(x => x.Item));

        foreach (var claim in _details.UnrealisedClaims)
        {
            var message = claim.Reason == UnrealisedClaimReason.NotInTarget
                ? $"The claim '{claim.Claim.Id}' replaces \"{claim.Claim.Find}\" with \"{claim.Claim.Replace}\", but the agent's text does not."
                : $"The claim '{claim.Claim.Id}' does not anchor in the base ({claim.AnchorFailure}).";
            items.Add(new ReviewItem(ReviewItemKind.UnrealisedClaim, [], claim.Claim.Id, claim.Claim.IntentId, message));
        }
        foreach (var edit in _details.Unanchored)
            items.Add(new ReviewItem(ReviewItemKind.UnanchoredEdit, [], edit.Edit.Id, edit.Edit.IntentId, $"The edit '{edit.Edit.Id}' was not applied: {Describe(edit.Reason)}."));
        foreach (var region in _details.UnanchoredRegions)
            items.Add(new ReviewItem(ReviewItemKind.UnanchoredRegion, [], null, region.IntentId, $"The region \"{region.Region.Find}\" of the intent '{region.IntentId}' does not anchor ({Describe(region.Reason)}); it claims nothing."));
        foreach (var change in changes.Where(c => c.State == ChangeState.Stale))
            items.Add(new ReviewItem(ReviewItemKind.Stale, [change.Id], change.Origin?.EditId, change.IntentId, $"The change '{change.Id}' is stale: the base changed where it applies, and it could not be placed again."));
        foreach (var method in new[] { AnchorMethod.Fuzzy, AnchorMethod.WhitespaceNormalized })
        {
            foreach (var change in underReview.Where(c => c.Origin?.Method == method))
            {
                var message = method == AnchorMethod.Fuzzy
                    ? $"The change '{change.Id}' at {Position(change)} was anchored fuzzily, with {change.Origin!.Score.ToString("P0", CultureInfo.InvariantCulture)} errors; check that it is in the right place."
                    : $"The change '{change.Id}' at {Position(change)} was anchored with white space normalised; check the white space of its replacement.";
                items.Add(new ReviewItem(method == AnchorMethod.Fuzzy ? ReviewItemKind.Fuzzy : ReviewItemKind.WhitespaceNormalized, [change.Id], change.Origin!.EditId, change.IntentId, message));
            }
        }

        var flagged = new HashSet<string>(items.SelectMany(i => i.ChangeIds), StringComparer.Ordinal);
        var pending = changes.Where(c => c.State == ChangeState.Pending && !flagged.Contains(c.Id));
        foreach (var change in pending.OrderBy(c => c.IntentId is null ? int.MaxValue : _index.IntentIndex[c.IntentId]))
            items.Add(new ReviewItem(ReviewItemKind.Pending, [change.Id], null, change.IntentId, $"The change '{change.Id}' at {Position(change)} replaces \"{Quote(change.Start, change.Length)}\" with \"{change.NewText}\"."));

        return new ReviewReport(items.ToImmutableArray(), ordered);
    }

    private static bool IsUnderReview(ProposedChange change) => change.State is ChangeState.Pending or ChangeState.Accepted or ChangeState.Modified;

    private IEnumerable<Violation> CheckPattern(PreservePattern pattern, ImmutableArray<ProposedChange> underReview, Func<AttributedText> preview, TimeSpan timeout)
    {
        var hits = new SortedSet<int>();
        try
        {
            var regex = pattern.ToRegex(timeout);
            // The matches and the changes are both in base order: a sweep. Changes that end before a match cannot
            // overlap a later one, so the first of them are skipped for good.
            var first = 0;
            for (var match = regex.Match(Base); match.Success; match = match.NextMatch())
            {
                if (match.Length == 0) continue;
                var end = match.Index + match.Length;
                while (first < underReview.Length && underReview[first].End < match.Index) first++;
                for (var c = first; c < underReview.Length && underReview[c].Start <= end; c++)
                {
                    var change = underReview[c];
                    if (Overlaps(match.Index, match.Length, change.Start, change.Length))
                        hits.Add(_index.ChangeIndex[change.Id]);
                }
            }
            var text = preview();
            var span = 0;
            for (var match = regex.Match(text.Text); match.Success; match = match.NextMatch())
            {
                if (match.Length == 0) continue;
                var end = match.Index + match.Length;
                while (span < text.Spans.Length && text.Spans[span].Start + text.Spans[span].Length <= match.Index) span++;
                for (var s = span; s < text.Spans.Length && text.Spans[s].Start < end; s++)
                {
                    if (text.Spans[s].Origin is ChangeOrigin origin && origin.ProposalId == Id && _index.ChangeIndex.TryGetValue(origin.ChangeId, out var c))
                        hits.Add(c);
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return [new Violation(ViolationKind.CheckFailed, [], pattern.Name, $"The preserved pattern '{pattern.Name}' could not be checked: it took longer than {timeout.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)} ms.")];
        }
        return hits.Select(c => new Violation(
            ViolationKind.PatternChanged,
            [_proposed[c].Id],
            pattern.Name,
            $"The change '{_proposed[c].Id}' at {Position(_proposed[c])} changes or introduces a match of the preserved pattern '{pattern.Name}'.")).ToList();
    }

    private IEnumerable<Violation> CheckInvariant(IInvariant invariant, InvariantContext context)
    {
        string name;
        try
        {
            name = invariant.Name ?? "(unnamed)";
        }
        catch (Exception e)
        {
            return [new Violation(ViolationKind.CheckFailed, [], "(unnamed)", $"An invariant failed to give its name: {e.Message}")];
        }

        List<InvariantViolation?> found;
        try
        {
            found = invariant.Check(context)?.Select(v => (InvariantViolation?)v).ToList() ?? [];
        }
        catch (Exception e)
        {
            return [new Violation(ViolationKind.CheckFailed, [], name, $"The invariant '{name}' failed: {e.GetType().Name}: {e.Message}")];
        }

        var result = new List<Violation>();
        foreach (var violation in found)
        {
            if (violation is null)
            {
                result.Add(new Violation(ViolationKind.CheckFailed, [], name, $"The invariant '{name}' reported null."));
                continue;
            }
            var unknown = violation.ChangeIds.FirstOrDefault(id => !_index.ChangeIndex.ContainsKey(id));
            if (unknown is not null)
            {
                result.Add(new Violation(ViolationKind.CheckFailed, [], name, $"The invariant '{name}' named the unknown change '{unknown}'."));
                continue;
            }
            var ids = violation.ChangeIds.Distinct(StringComparer.Ordinal).OrderBy(id => _index.ChangeIndex[id]).ToImmutableArray();
            result.Add(new Violation(ViolationKind.Invariant, ids, name, violation.Message));
        }
        return result;
    }

    private string Position(ProposedChange change)
    {
        var (line, column) = LineAndColumn(change.Start);
        return $"line {line.ToString(CultureInfo.InvariantCulture)}, column {column.ToString(CultureInfo.InvariantCulture)}";
    }

    private (int Line, int Column) LineAndColumn(int offset)
    {
        var lineStarts = LazyInitializer.EnsureInitialized(ref _lineStarts, () => EditAnchorer.LineStarts(Base))!;
        var line = Array.BinarySearch(lineStarts, offset);
        if (line < 0) line = ~line - 1;
        return (line + 1, offset - lineStarts[line] + 1);
    }

    private string Quote(int start, int length)
        => length <= 40 ? Base.Substring(start, length) : Base.Substring(start, 37) + "...";

    private static string Describe(UnanchoredReason reason)
        => reason switch
        {
            UnanchoredReason.NotFound => "not found",
            UnanchoredReason.Ambiguous => "ambiguous",
            UnanchoredReason.OccurrenceOutOfRange => "occurrence out of range",
            UnanchoredReason.Overlaps => "overlaps an earlier change",
            _ => "unknown intent",
        };

    private Proposal WithDetails(ProposalDetails details)
        => new(Id, _attributedBase, BaseHash, Intents, _proposed, ChoiceGroups, _index, _decisions, details);
}
