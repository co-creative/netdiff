using System.Text.Json.Serialization;

namespace Net.Code.DiffMatchPatch.Review.Json;

// The stored form of a proposal, "dmp.proposal/1". Enums are written as camelCase strings by ProposalJson; every
// member is nullable so that a missing value is reported with its path instead of failing the whole document.

internal sealed class ProposalDocument
{
    public string? Format { get; set; }
    public string? Id { get; set; }
    public BaseDocument? Base { get; set; }
    public AnchorOptionsDocument? AnchorOptions { get; set; }
    public BriefDocument? Brief { get; set; }
    public List<IntentDocument?>? Intents { get; set; }
    public List<ChangeDocument?>? Changes { get; set; }
    public List<ChoiceGroupDocument>? ChoiceGroups { get; set; }
    public List<UnanchoredEditDocument?>? UnanchoredEdits { get; set; }
    public Dictionary<string, List<RangeDocument?>?>? Regions { get; set; }
    public List<UnanchoredRegionDocument?>? UnanchoredRegions { get; set; }
    public List<string?>? Unclaimed { get; set; }
    public List<UnrealisedClaimDocument?>? UnrealisedClaims { get; set; }
    public List<RevisionRequestDocument?>? RevisionRequests { get; set; }
    public List<RetiredChangeDocument?>? RetiredChanges { get; set; }
}

internal sealed class RevisionRequestDocument
{
    public string? IntentId { get; set; }
    public string? ChangeId { get; set; }
    public string? Comment { get; set; }
    public MetadataDocument? Metadata { get; set; }
}

internal sealed class RetiredChangeDocument
{
    public string? Id { get; set; }
    public string? IntentId { get; set; }
}

internal sealed class BaseDocument
{
    public string? Text { get; set; }
    public string? Hash { get; set; }
    public List<SpanDocument?>? Spans { get; set; }
}

internal sealed class SpanDocument
{
    public int Start { get; set; }
    public int Length { get; set; }
    public OriginDocument? Origin { get; set; }
}

internal sealed class OriginDocument
{
    public string? Kind { get; set; }
    public int? BaseStart { get; set; }
    public string? ProposalId { get; set; }
    public string? ChangeId { get; set; }
    public string? IntentId { get; set; }
    public string? State { get; set; }
    public MetadataDocument? Decision { get; set; }
}

internal sealed class MetadataDocument
{
    public string? Actor { get; set; }
    public DateTimeOffset? At { get; set; }
    public string? Comment { get; set; }
    public Dictionary<string, string>? Properties { get; set; }
}

internal sealed class RangeDocument
{
    public int Start { get; set; }
    public int Length { get; set; }
}

internal sealed class AnchorOptionsDocument
{
    public bool AllowWhitespaceNormalization { get; set; } = true;
    public bool AllowFuzzy { get; set; }
    public double MatchThreshold { get; set; } = 0.5;
    public int MaxCandidates { get; set; } = 5;
    public string? Granularity { get; set; }
}

internal sealed class BriefDocument
{
    public List<RangeDocument?>? Scope { get; set; }
    public List<RangeDocument?>? Protect { get; set; }
    public List<PatternDocument?>? Preserve { get; set; }
    public List<string?>? Invariants { get; set; }
}

internal sealed class PatternDocument
{
    public string? Name { get; set; }
    public string? Pattern { get; set; }
    public List<string>? Options { get; set; }
}

internal sealed class IntentDocument
{
    public string? Id { get; set; }
    public string? Description { get; set; }
    public string? Rationale { get; set; }
    public string? Cohesion { get; set; }
    public List<string?>? Requires { get; set; }
    public string? Producer { get; set; }
    public List<RegionDocument?>? Within { get; set; }
    public MetadataDocument? SplitBy { get; set; }
    public List<ReasonDocument?>? EarlierReasons { get; set; }
}

internal sealed class ReasonDocument
{
    public string? Description { get; set; }
    public string? Rationale { get; set; }
}

internal sealed class RegionDocument
{
    public string? Find { get; set; }
    public string? Before { get; set; }
    public string? After { get; set; }
    public string? Occurrence { get; set; }
}

internal sealed class EditDocument
{
    public string? Id { get; set; }
    public string? IntentId { get; set; }
    public string? Find { get; set; }
    public string? Replace { get; set; }
    public string? Before { get; set; }
    public string? After { get; set; }
    public string? Occurrence { get; set; }
    public string? ChoiceKey { get; set; }
}

internal sealed class ChangeDocument
{
    public string? Id { get; set; }
    public string? IntentId { get; set; }
    public int Start { get; set; }
    public int Length { get; set; }
    public string? NewText { get; set; }
    public string? Association { get; set; }
    public string? ChoiceKey { get; set; }
    public AnchorOriginDocument? Origin { get; set; }
    public RangeDocument? StaleRange { get; set; }
    public string? State { get; set; }
    public string? ModifiedText { get; set; }
    public MetadataDocument? Decision { get; set; }
}

internal sealed class AnchorOriginDocument
{
    public EditDocument? Edit { get; set; }
    public string? Method { get; set; }
    public double Score { get; set; }
    public int MatchStart { get; set; }
    public int MatchLength { get; set; }
    public int Occurrence { get; set; } = 1;
}

internal sealed class ChoiceGroupDocument
{
    public string? Key { get; set; }
    public List<string>? ChangeIds { get; set; }
}

internal sealed class CandidateDocument
{
    public int Start { get; set; }
    public int Length { get; set; }
    public int Line { get; set; }
    public int Column { get; set; }
    public double? Score { get; set; }
}

internal sealed class UnanchoredEditDocument
{
    public EditDocument? Edit { get; set; }
    public string? Reason { get; set; }
    public List<CandidateDocument?>? Candidates { get; set; }
    public string? OverlapsChangeId { get; set; }
}

internal sealed class UnanchoredRegionDocument
{
    public string? IntentId { get; set; }
    public RegionDocument? Region { get; set; }
    public string? Reason { get; set; }
    public List<CandidateDocument?>? Candidates { get; set; }
}

internal sealed class UnrealisedClaimDocument
{
    public EditDocument? Claim { get; set; }
    public string? Reason { get; set; }
    public string? AnchorFailure { get; set; }
    public List<CandidateDocument?>? Candidates { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ProposalDocument))]
internal sealed partial class ProposalJsonContext : JsonSerializerContext;
