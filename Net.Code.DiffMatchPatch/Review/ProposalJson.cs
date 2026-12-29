using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;

using Net.Code.DiffMatchPatch.Review.Json;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Stores proposals as JSON, in the format <c>"dmp.proposal/1"</c>: every part of a proposal (base text with its hash
/// and, when attributed, its spans; brief; intents; changes with their states, origins and decision metadata; choice
/// groups; unanchored edits and regions; the claims of a hybrid proposal; the requests for a revision). Property names are camelCase and enum values
/// camelCase strings. Serialization uses a source-generated serializer context, so it works with trimming and native AOT.
/// </summary>
[Experimental("DMP0001")]
public static class ProposalJson
{
    /// <summary>The format this version of the library writes: <c>"dmp.proposal/1"</c>.</summary>
    public const string Format = "dmp.proposal/1";

    private const string FormatPrefix = "dmp.proposal/";
    private const int MajorVersion = 1;

    /// <summary>Write a proposal as JSON. Custom invariants of the brief are written by their <see cref="IInvariant.Name"/>.</summary>
    /// <param name="proposal">The proposal.</param>
    /// <returns>The JSON document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="proposal"/> is null.</exception>
    public static string Serialize(Proposal proposal)
    {
        if (proposal is null) throw new ArgumentNullException(nameof(proposal));
        var details = proposal.Details;
        var attributed = proposal.AttributedBase;
        var document = new ProposalDocument
        {
            Format = Format,
            Id = proposal.Id,
            Base = new BaseDocument
            {
                Text = proposal.Base,
                Hash = proposal.BaseHash,
                Spans = attributed.Equals(AttributedText.FromBase(proposal.Base)) ? null : attributed.Spans.Select(ToDocument).ToNullableList(),
            },
            AnchorOptions = new AnchorOptionsDocument
            {
                AllowWhitespaceNormalization = details.Options.AllowWhitespaceNormalization,
                AllowFuzzy = details.Options.AllowFuzzy,
                MatchThreshold = details.Options.MatchThreshold,
                MaxCandidates = details.Options.MaxCandidates,
                Granularity = JsonNames.Name(JsonNames.Granularities, details.Options.Granularity),
            },
            Brief = proposal.Brief.IsEmpty ? null : new BriefDocument
            {
                Scope = Ranges(proposal.Brief.Scope),
                Protect = Ranges(proposal.Brief.Protect),
                Preserve = proposal.Brief.Preserve.IsEmpty ? null : proposal.Brief.Preserve.Select(p => new PatternDocument
                {
                    Name = p.Name,
                    Pattern = p.Pattern,
                    Options = p.Options == RegexOptions.None ? null : JsonNames.RegexFlags.Where(f => (p.Options & f.Value) != 0).Select(f => f.Name).ToList(),
                }).ToNullableList(),
                Invariants = proposal.Brief.Invariants.IsEmpty ? null : proposal.Brief.Invariants.Select(i => i.Name).ToNullableList(),
            },
            Intents = proposal.Intents.Select(intent => new IntentDocument
            {
                Id = intent.Id,
                Description = intent.Description,
                Rationale = intent.Rationale,
                Cohesion = JsonNames.Name(JsonNames.Cohesions, intent.Cohesion),
                Requires = intent.Requires.IsEmpty ? null : intent.Requires.ToNullableList(),
                Producer = intent.Producer,
                Within = intent.Within.IsEmpty ? null : intent.Within.Select(ToDocument).ToNullableList(),
                SplitBy = ToDocument(intent.SplitBy),
                EarlierReasons = intent.EarlierReasons.IsEmpty ? null
                    : intent.EarlierReasons.Select(reason => new ReasonDocument { Description = reason.Description, Rationale = reason.Rationale }).ToNullableList(),
            }).ToNullableList(),
            Changes = proposal.Changes.Select(change => new ChangeDocument
            {
                Id = change.Id,
                IntentId = change.IntentId,
                Start = change.Start,
                Length = change.Length,
                NewText = change.ProposedText ?? change.NewText,
                Association = JsonNames.Name(JsonNames.Associations, change.Association),
                ChoiceKey = change.ChoiceKey,
                Origin = change.Origin is { } origin ? new AnchorOriginDocument
                {
                    Edit = ToDocument(origin.Edit),
                    Method = JsonNames.Name(JsonNames.AnchorMethods, origin.Method),
                    Score = origin.Score,
                    MatchStart = origin.MatchStart,
                    MatchLength = origin.MatchLength,
                    Occurrence = origin.Occurrence,
                } : null,
                StaleRange = change.StaleRange is { } stale ? new RangeDocument { Start = stale.Start, Length = stale.Length } : null,
                State = JsonNames.Name(JsonNames.ChangeStates, change.State),
                ModifiedText = change.State == ChangeState.Modified ? change.NewText : null,
                Decision = ToDocument(change.Decision),
            }).ToNullableList(),
            ChoiceGroups = proposal.ChoiceGroups.IsEmpty ? null : proposal.ChoiceGroups.Select(g => new ChoiceGroupDocument { Key = g.Key, ChangeIds = g.ChangeIds.ToList() }).ToList(),
            UnanchoredEdits = details.Unanchored.IsEmpty ? null : details.Unanchored.Select(u => new UnanchoredEditDocument
            {
                Edit = ToDocument(u.Edit),
                Reason = JsonNames.Name(JsonNames.UnanchoredReasons, u.Reason),
                Candidates = Candidates(u.Candidates),
                OverlapsChangeId = u.OverlapsChangeId,
            }).ToNullableList(),
            Regions = details.Regions.IsEmpty ? null : details.Regions.OrderBy(r => r.Key, StringComparer.Ordinal).ToDictionary(r => r.Key, r => Ranges(r.Value), StringComparer.Ordinal),
            UnanchoredRegions = details.UnanchoredRegions.IsEmpty ? null : details.UnanchoredRegions.Select(u => new UnanchoredRegionDocument
            {
                IntentId = u.IntentId,
                Region = ToDocument(u.Region),
                Reason = JsonNames.Name(JsonNames.UnanchoredReasons, u.Reason),
                Candidates = Candidates(u.Candidates),
            }).ToNullableList(),
            Unclaimed = details.Unclaimed.IsEmpty ? null : details.Unclaimed.ToNullableList(),
            UnrealisedClaims = details.UnrealisedClaims.IsEmpty ? null : details.UnrealisedClaims.Select(u => new UnrealisedClaimDocument
            {
                Claim = ToDocument(u.Claim),
                Reason = JsonNames.Name(JsonNames.UnrealisedClaimReasons, u.Reason),
                AnchorFailure = u.AnchorFailure is { } failure ? JsonNames.Name(JsonNames.UnanchoredReasons, failure) : null,
                Candidates = Candidates(u.Candidates),
            }).ToNullableList(),
            RevisionRequests = details.Requests.IsEmpty ? null : details.Requests.Select(r => new RevisionRequestDocument
            {
                IntentId = r.IntentId,
                ChangeId = r.ChangeId,
                Comment = r.Comment,
                Metadata = ToDocument(r.Metadata),
            }).ToNullableList(),
            RetiredChanges = details.RetiredChanges.IsEmpty ? null : details.RetiredChanges.OrderBy(r => r.Key, StringComparer.Ordinal)
                .Select(r => new RetiredChangeDocument { Id = r.Key, IntentId = r.Value }).ToNullableList(),
        };
        return JsonSerializer.Serialize(document, ProposalJsonContext.Default.ProposalDocument);
    }

    /// <summary>
    /// Read a proposal that <see cref="Serialize"/> wrote. The document is verified: the base hash must match the base
    /// text, and the changes, ids and references must form a valid proposal. Properties this version does not know are
    /// ignored. Custom invariants are resolved by name with <paramref name="invariantResolver"/>; a name it does not
    /// resolve becomes an invariant that <see cref="Proposal.Review"/> reports as <see cref="ViolationKind.CheckFailed"/>,
    /// so a stored proposal always loads.
    /// </summary>
    /// <param name="json">The JSON document.</param>
    /// <param name="invariantResolver">Gives the invariant of a name, or <see langword="null"/> when it does not know it; <see langword="null"/> to resolve none.</param>
    /// <returns>The proposal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="InvalidDataException">
    /// The document is not valid JSON, is not a proposal, its base hash does not match its base text, or its contents do
    /// not form a valid proposal; the message gives the JSON path.
    /// </exception>
    /// <exception cref="NotSupportedException">The document's format has a major version this library does not read.</exception>
    public static Proposal Deserialize(string json, Func<string, IInvariant?>? invariantResolver = null)
    {
        if (json is null) throw new ArgumentNullException(nameof(json));
        ProposalDocument document;
        try
        {
            using var parsed = JsonDocument.Parse(json);
            CheckFormat(parsed.RootElement);
            document = parsed.RootElement.Deserialize(ProposalJsonContext.Default.ProposalDocument)
                ?? throw Invalid("$", "The document is null.");
        }
        catch (JsonException e)
        {
            throw Invalid(e.Path ?? "$", e.Message, e);
        }
        return new Reader(invariantResolver).Read(document);
    }

    private static void CheckFormat(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String)
            throw Invalid("$.format", "The document has no format; it is not a stored proposal.");
        var value = format.GetString()!;
        if (!value.StartsWith(FormatPrefix, StringComparison.Ordinal)
            || !int.TryParse(value.Substring(FormatPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var major))
            throw Invalid("$.format", $"The format '{value}' is not a stored proposal.");
        if (major > MajorVersion)
            throw new NotSupportedException($"The format '{value}' is newer than this library reads ('{Format}').");
        if (major < 1)
            throw Invalid("$.format", $"The format '{value}' is not a stored proposal.");
    }

    private static List<T?> ToNullableList<T>(this IEnumerable<T> items) where T : class => [.. items];

    private static InvalidDataException Invalid(string path, string message, Exception? inner = null)
        => new($"{path}: {message}", inner);

    private static SpanDocument ToDocument(AttributedSpan span)
        => new()
        {
            Start = span.Start,
            Length = span.Length,
            Origin = span.Origin switch
            {
                BaseOrigin b => new OriginDocument { Kind = "base", BaseStart = b.BaseStart },
                ChangeOrigin c => new OriginDocument
                {
                    Kind = "change",
                    ProposalId = c.ProposalId,
                    ChangeId = c.ChangeId,
                    IntentId = c.IntentId,
                    State = JsonNames.Name(JsonNames.ChangeStates, c.State),
                    Decision = ToDocument(c.Decision),
                },
                _ => new OriginDocument { Kind = "external" },
            },
        };

    private static MetadataDocument? ToDocument(DecisionMetadata? metadata)
        => metadata is null ? null : new MetadataDocument
        {
            Actor = metadata.Actor,
            At = metadata.At,
            Comment = metadata.Comment,
            Properties = metadata.Properties.IsEmpty ? null : metadata.Properties.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal),
        };

    private static RegionDocument ToDocument(RegionAnchor region)
        => new() { Find = region.Find, Before = region.Before, After = region.After, Occurrence = Occurrence(region.Occurrence) };

    private static EditDocument ToDocument(AgentEdit edit)
        => new()
        {
            Id = edit.Id,
            IntentId = edit.IntentId,
            Find = edit.Find,
            Replace = edit.Replace,
            Before = edit.Before,
            After = edit.After,
            Occurrence = Occurrence(edit.Occurrence),
            ChoiceKey = edit.ChoiceKey,
        };

    private static string? Occurrence(Occurrence occurrence) => occurrence.Kind == OccurrenceKind.One ? null : occurrence.ToString();

    private static List<RangeDocument?>? Ranges(ImmutableArray<TextRange> ranges)
        => ranges.IsEmpty ? null : ranges.Select(r => (RangeDocument?)new RangeDocument { Start = r.Start, Length = r.Length }).ToList();

    private static List<CandidateDocument?>? Candidates(ImmutableArray<AnchorCandidate> candidates)
        => candidates.IsEmpty ? null : candidates.Select(c => (CandidateDocument?)new CandidateDocument { Start = c.Start, Length = c.Length, Line = c.Line, Column = c.Column, Score = c.Score }).ToList();

    /// <summary>Turns a document into a proposal, reporting what is missing or invalid with its JSON path.</summary>
    private sealed class Reader(Func<string, IInvariant?>? invariantResolver)
    {
        public Proposal Read(ProposalDocument document)
        {
            var id = Required(document.Id, "$.id");
            var baseDocument = Required(document.Base, "$.base");
            var text = Required(baseDocument.Text, "$.base.text");
            var hash = Required(baseDocument.Hash, "$.base.hash");
            if (!string.Equals(hash, Proposal.ComputeBaseHash(text), StringComparison.Ordinal))
                throw Invalid("$.base.hash", "The base hash does not match the base text: the base was changed after the proposal was stored.");
            var attributedBase = baseDocument.Spans is null ? AttributedText.FromBase(text) : ReadSpans(text, baseDocument.Spans);

            var intents = Items(document.Intents, "$.intents", ReadIntent).ToImmutableArray();
            var intentIds = new HashSet<string>(intents.Select(i => i.Id), StringComparer.Ordinal);
            for (var i = 0; i < intents.Length; i++)
            {
                var unknown = intents[i].Requires.FirstOrDefault(r => !intentIds.Contains(r));
                if (unknown is not null)
                    throw Invalid($"$.intents[{i}].requires", $"The intent requires the unknown intent '{unknown}'.");
            }

            var changes = new List<ProposedChange>();
            var decisions = ImmutableDictionary.CreateBuilder<string, ChangeDecision>(StringComparer.Ordinal);
            var changeDocuments = document.Changes ?? [];
            for (var i = 0; i < changeDocuments.Count; i++)
            {
                var path = $"$.changes[{i}]";
                var (change, decision) = ReadChange(Required(changeDocuments[i], path), path);
                if (change.IntentId is not null && !intentIds.Contains(change.IntentId))
                    throw Invalid(path + ".intentId", $"The change names the unknown intent '{change.IntentId}'.");
                if ((long)change.Start + change.Length > text.Length)
                    throw Invalid(path, $"The change falls outside the base of length {text.Length}.");
                changes.Add(change);
                if (decision is { } d) decisions[change.Id] = d;
            }
            var changeIds = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < changes.Count; i++)
            {
                if (!changeIds.Add(changes[i].Id))
                    throw Invalid($"$.changes[{i}].id", $"Two changes have the id '{changes[i].Id}'.");
            }

            var optionsDocument = document.AnchorOptions ?? new AnchorOptionsDocument();
            var details = new ProposalDetails
            {
                Options = Guard("$.anchorOptions", () => new AnchorOptions
                {
                    AllowWhitespaceNormalization = optionsDocument.AllowWhitespaceNormalization,
                    AllowFuzzy = optionsDocument.AllowFuzzy,
                    MatchThreshold = optionsDocument.MatchThreshold,
                    MaxCandidates = optionsDocument.MaxCandidates,
                    // 2.0 did not write it: its changes were narrowed to characters.
                    Granularity = optionsDocument.Granularity is null
                        ? DiffGranularity.Character
                        : Enum<DiffGranularity>(JsonNames.Granularities, optionsDocument.Granularity, "$.anchorOptions.granularity"),
                }),
                Brief = document.Brief is null ? Brief.Empty : ReadBrief(document.Brief, text.Length),
                Unanchored = Items(document.UnanchoredEdits, "$.unanchoredEdits", (u, path) => new UnanchoredEdit(
                    ReadEdit(Required(u.Edit, path + ".edit"), path + ".edit", requireId: true),
                    Enum<UnanchoredReason>(JsonNames.UnanchoredReasons, u.Reason, path + ".reason"),
                    ReadCandidates(u.Candidates, path + ".candidates"),
                    u.OverlapsChangeId)).ToImmutableArray(),
                Regions = (document.Regions ?? []).ToImmutableDictionary(
                    pair => intentIds.Contains(pair.Key) ? pair.Key : throw Invalid($"$.regions.{pair.Key}", $"The regions name the unknown intent '{pair.Key}'."),
                    pair => Items(pair.Value, $"$.regions.{pair.Key}", ReadRange).ToImmutableArray(),
                    StringComparer.Ordinal),
                UnanchoredRegions = Items(document.UnanchoredRegions, "$.unanchoredRegions", (u, path) => new UnanchoredRegion(
                    Required(u.IntentId, path + ".intentId"),
                    ReadRegion(Required(u.Region, path + ".region"), path + ".region"),
                    Enum<UnanchoredReason>(JsonNames.UnanchoredReasons, u.Reason, path + ".reason"),
                    ReadCandidates(u.Candidates, path + ".candidates"))).ToImmutableArray(),
                Unclaimed = Items(document.Unclaimed, "$.unclaimed", (claimed, path) => changeIds.Contains(claimed)
                    ? claimed
                    : throw Invalid(path, $"The unclaimed change '{claimed}' is not a change of the proposal.")).ToImmutableArray(),
                UnrealisedClaims = Items(document.UnrealisedClaims, "$.unrealisedClaims", (u, path) => new UnrealisedClaim(
                    ReadEdit(Required(u.Claim, path + ".claim"), path + ".claim", requireId: true),
                    Enum<UnrealisedClaimReason>(JsonNames.UnrealisedClaimReasons, u.Reason, path + ".reason"),
                    u.AnchorFailure is null ? null : Enum<UnanchoredReason>(JsonNames.UnanchoredReasons, u.AnchorFailure, path + ".anchorFailure"),
                    ReadCandidates(u.Candidates, path + ".candidates"))).ToImmutableArray(),
                Requests = Items(document.RevisionRequests, "$.revisionRequests", (r, path) => ReadRequest(r, path, intentIds, changes, decisions)).ToImmutableArray(),
                RetiredChanges = ReadRetired(document.RetiredChanges, intentIds, changeIds),
            };

            try
            {
                return Proposal.Restore(attributedBase, intents, changes, id, details, decisions.ToImmutable());
            }
            catch (ArgumentException e)
            {
                throw Invalid("$.changes", e.Message, e);
            }
        }

        private static RevisionRequest ReadRequest(
            RevisionRequestDocument request,
            string path,
            HashSet<string> intentIds,
            List<ProposedChange> changes,
            ImmutableDictionary<string, ChangeDecision>.Builder decisions)
        {
            if (request.IntentId is null == request.ChangeId is null)
                throw Invalid(path, "A request for a revision names an intent or a change, and not both.");
            if (request.IntentId is not null && !intentIds.Contains(request.IntentId))
                throw Invalid(path + ".intentId", $"The request names the unknown intent '{request.IntentId}'.");
            if (request.ChangeId is not null && changes.TrueForAll(c => c.Id != request.ChangeId))
                throw Invalid(path + ".changeId", $"The request names the unknown change '{request.ChangeId}'.");
            var open = changes.Exists(c => (request.ChangeId is null ? c.IntentId == request.IntentId : c.Id == request.ChangeId)
                && (!decisions.TryGetValue(c.Id, out var decision) || decision.State is ChangeState.Pending or ChangeState.Stale));
            if (!open)
                throw Invalid(path, $"The request is about '{request.IntentId ?? request.ChangeId}', which has no change left to decide.");
            return new RevisionRequest(request.IntentId, request.ChangeId, Required(request.Comment, path + ".comment"), ReadMetadata(request.Metadata));
        }

        private static ImmutableDictionary<string, string?> ReadRetired(List<RetiredChangeDocument?>? retired, HashSet<string> intentIds, HashSet<string> changeIds)
        {
            var result = ImmutableDictionary.CreateBuilder<string, string?>(StringComparer.Ordinal);
            foreach (var (id, intentId, path) in Items(retired, "$.retiredChanges", (r, path) => (Required(r.Id, path + ".id"), r.IntentId, path)))
            {
                if (changeIds.Contains(id) || result.ContainsKey(id))
                    throw Invalid(path + ".id", $"The retired change '{id}' is still a change of the proposal, or is listed twice.");
                if (intentId is not null && !intentIds.Contains(intentId))
                    throw Invalid(path + ".intentId", $"The retired change names the unknown intent '{intentId}'.");
                result.Add(id, intentId);
            }
            return result.ToImmutable();
        }

        private static AttributedText ReadSpans(string text, List<SpanDocument?> spans)
        {
            var builder = ImmutableArray.CreateBuilder<AttributedSpan>(spans.Count);
            var position = 0;
            for (var i = 0; i < spans.Count; i++)
            {
                var path = $"$.base.spans[{i}]";
                var span = Required(spans[i], path);
                if (span.Start != position || span.Length <= 0 || (long)span.Start + span.Length > text.Length)
                    throw Invalid(path, "The spans must cover the base text in order, without gaps or empty spans.");
                var origin = Required(span.Origin, path + ".origin");
                SpanOrigin value = origin.Kind switch
                {
                    "base" => Guard(path + ".origin", () => new BaseOrigin(origin.BaseStart ?? throw Invalid(path + ".origin.baseStart", "The value is missing."))),
                    "change" => Guard(path + ".origin", () => new ChangeOrigin(
                        Required(origin.ProposalId, path + ".origin.proposalId"),
                        Required(origin.ChangeId, path + ".origin.changeId"),
                        origin.IntentId,
                        Enum<ChangeState>(JsonNames.ChangeStates, origin.State, path + ".origin.state"),
                        ReadMetadata(origin.Decision))),
                    "external" => External,
                    _ => throw Invalid(path + ".origin.kind", $"Unknown origin kind '{origin.Kind}'."),
                };
                builder.Add(new AttributedSpan(span.Start, span.Length, value));
                position += span.Length;
            }
            if (position != text.Length)
                throw Invalid("$.base.spans", "The spans must cover the base text.");
            return new AttributedText(text, builder.MoveToImmutable());
        }

        private static readonly ExternalOrigin External = new();

        private Brief ReadBrief(BriefDocument brief, int baseLength)
        {
            ImmutableArray<TextRange> Ranges(List<RangeDocument?>? ranges, string path)
                => Items(ranges, path, (r, p) =>
                {
                    var range = ReadRange(r, p);
                    return range.End <= baseLength ? range : throw Invalid(p, $"The range ends after the base of length {baseLength}.");
                }).ToImmutableArray();

            return new Brief
            {
                Scope = Ranges(brief.Scope, "$.brief.scope"),
                Protect = Ranges(brief.Protect, "$.brief.protect"),
                Preserve = Items(brief.Preserve, "$.brief.preserve", (p, path) =>
                {
                    var options = RegexOptions.None;
                    foreach (var name in p.Options ?? [])
                    {
                        var flag = Array.FindIndex(JsonNames.RegexFlags, f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
                        if (flag < 0) throw Invalid(path + ".options", $"Unknown regular expression option '{name}'.");
                        options |= JsonNames.RegexFlags[flag].Value;
                    }
                    return Guard(path, () => new PreservePattern(Required(p.Name, path + ".name"), Required(p.Pattern, path + ".pattern"), options));
                }).ToImmutableArray(),
                Invariants = Items(brief.Invariants, "$.brief.invariants", (name, _) => invariantResolver?.Invoke(name) ?? new UnresolvedInvariant(name)).ToImmutableArray(),
            };
        }

        private static Intent ReadIntent(IntentDocument intent, string path)
            => Guard(path, () => new Intent(Required(intent.Id, path + ".id"), Required(intent.Description, path + ".description"))
            {
                Rationale = intent.Rationale,
                Cohesion = intent.Cohesion is null ? Cohesion.Atomic : Enum<Cohesion>(JsonNames.Cohesions, intent.Cohesion, path + ".cohesion"),
                Requires = Items(intent.Requires, path + ".requires", (r, _) => r).ToImmutableArray(),
                Producer = intent.Producer,
                Within = Items(intent.Within, path + ".within", ReadRegion).ToImmutableArray(),
                SplitBy = ReadMetadata(intent.SplitBy),
                EarlierReasons = Items(intent.EarlierReasons, path + ".earlierReasons", (reason, at) => new RevisedReason(Required(reason.Description, at + ".description")) { Rationale = reason.Rationale }).ToImmutableArray(),
            });

        private static (ProposedChange Change, ChangeDecision? Decision) ReadChange(ChangeDocument change, string path)
        {
            var state = change.State is null ? ChangeState.Pending : Enum<ChangeState>(JsonNames.ChangeStates, change.State, path + ".state");
            var proposed = Guard(path, () => new ProposedChange(Required(change.Id, path + ".id"), change.IntentId, change.Start, change.Length, Required(change.NewText, path + ".newText"))
            {
                Association = change.Association is null ? Association.Before : Enum<Association>(JsonNames.Associations, change.Association, path + ".association"),
                ChoiceKey = change.ChoiceKey,
                Origin = change.Origin is { } origin ? new AnchorOrigin(
                    ReadEdit(Required(origin.Edit, path + ".origin.edit"), path + ".origin.edit", requireId: true),
                    Enum<AnchorMethod>(JsonNames.AnchorMethods, origin.Method, path + ".origin.method"),
                    origin.Score,
                    origin.MatchStart,
                    origin.MatchLength,
                    origin.Occurrence) : null,
                StaleRange = change.StaleRange is { } stale ? ReadRange(stale, path + ".staleRange") : null,
            });
            if (state == ChangeState.Modified && change.ModifiedText is null)
                throw Invalid(path + ".modifiedText", "A modified change needs the reviewer's text.");
            var metadata = ReadMetadata(change.Decision);
            var decision = state == ChangeState.Pending && metadata is null
                ? (ChangeDecision?)null
                : new ChangeDecision(state, state == ChangeState.Modified ? change.ModifiedText : null, metadata);
            return (proposed, decision);
        }

        private static AgentEdit ReadEdit(EditDocument edit, string path, bool requireId)
        {
            var occurrence = JsonNames.TryParseOccurrence(edit.Occurrence, out var o) ? o : throw Invalid(path + ".occurrence", $"Unknown occurrence '{edit.Occurrence}'.");
            return Guard(path, () => new AgentEdit(Required(edit.IntentId, path + ".intentId"), Required(edit.Find, path + ".find"), Required(edit.Replace, path + ".replace"))
            {
                Id = requireId ? Required(edit.Id, path + ".id") : edit.Id,
                Before = edit.Before,
                After = edit.After,
                Occurrence = occurrence,
                ChoiceKey = edit.ChoiceKey,
            });
        }

        private static RegionAnchor ReadRegion(RegionDocument region, string path)
        {
            var occurrence = JsonNames.TryParseOccurrence(region.Occurrence, out var o) ? o : throw Invalid(path + ".occurrence", $"Unknown occurrence '{region.Occurrence}'.");
            return Guard(path, () => new RegionAnchor(Required(region.Find, path + ".find")) { Before = region.Before, After = region.After, Occurrence = occurrence });
        }

        private static TextRange ReadRange(RangeDocument range, string path) => Guard(path, () => new TextRange(range.Start, range.Length));

        private static ImmutableArray<AnchorCandidate> ReadCandidates(List<CandidateDocument?>? candidates, string path)
            => Items(candidates, path, (c, p) => new AnchorCandidate(c.Start, c.Length, c.Line, c.Column, c.Score)).ToImmutableArray();

        private static DecisionMetadata? ReadMetadata(MetadataDocument? metadata)
            => metadata is null ? null : new DecisionMetadata(metadata.Actor, metadata.At, metadata.Comment)
            {
                Properties = metadata.Properties?.ToImmutableDictionary(StringComparer.Ordinal) ?? ImmutableDictionary<string, string>.Empty,
            };

        private static IEnumerable<TResult> Items<TItem, TResult>(List<TItem?>? items, string path, Func<TItem, string, TResult> read) where TItem : class
        {
            if (items is null) yield break;
            for (var i = 0; i < items.Count; i++)
            {
                var itemPath = $"{path}[{i}]";
                yield return read(Required(items[i], itemPath), itemPath);
            }
        }

        private static T Enum<T>(string[] names, string? name, string path) where T : struct, System.Enum
            => JsonNames.TryParse<T>(names, name, out var value) ? value : throw Invalid(path, $"Unknown value '{name}'.");

        private static T Required<T>(T? value, string path) where T : class
            => value ?? throw Invalid(path, "The value is missing.");

        private static T Guard<T>(string path, Func<T> create)
        {
            try
            {
                return create();
            }
            catch (ArgumentException e)
            {
                throw Invalid(path, e.Message, e);
            }
        }
    }

    /// <summary>An invariant whose name the resolver did not know when the proposal was loaded: it reports that it could not run.</summary>
    private sealed class UnresolvedInvariant(string name) : IInvariant
    {
        public string Name => name;

        public IEnumerable<InvariantViolation> Check(InvariantContext context)
            => throw new InvalidOperationException($"The invariant '{name}' was not resolved when the proposal was loaded.");

        public override bool Equals(object? obj) => obj is UnresolvedInvariant other && other.Name == Name;

        public override int GetHashCode() => Name.GetHashCode();
    }
}
