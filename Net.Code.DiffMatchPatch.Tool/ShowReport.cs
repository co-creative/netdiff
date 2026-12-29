using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>
/// What <c>netdiff show</c> and the commands of an agent report, as text and as JSON. The JSON follows the experimental review API: it can change in a
/// minor version (docs/CLI.md says so).
/// </summary>
internal sealed record ShowReport
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public required string Document { get; init; }

    public required string Proposal { get; init; }

    /// <summary>Whether the document still is the text the proposal was made for.</summary>
    public required DocumentStatus DocumentStatus { get; init; }

    public required int Pending { get; init; }

    /// <summary>
    /// Whether an item needs more than a decision. An accepted change that only lacks a reason does not: a person decided
    /// on it, and nobody can add the reason afterwards. The library's report does count it.
    /// </summary>
    public required bool RequiresAttention { get; init; }

    /// <summary>The report's items: those that require attention, the pending ones, and accepted changes without a reason.</summary>
    public required ImmutableArray<Item> Items { get; init; }

    public required ImmutableArray<Reason> Intents { get; init; }

    public required ImmutableArray<Change> Changes { get; init; }

    /// <summary>The reviewer's open requests, as <see cref="Review.Proposal.GetRevisionFeedbackJson"/> gives them.</summary>
    public JsonArray? RevisionRequests { get; init; }

    /// <summary>The edits without a place, as <see cref="AnchorReport.ToFeedbackJson"/> gives them.</summary>
    public JsonArray? UnanchoredEdits { get; init; }

    /// <summary>The reasons of an agent that match no difference between the two files.</summary>
    public ImmutableArray<Claim>? UnrealisedClaims { get; init; }

    /// <summary>Whether the operation stored the proposal; null when it only reports.</summary>
    public bool? Stored { get; init; }

    /// <summary>What the agent has to do next, as text; empty when nothing.</summary>
    [JsonIgnore]
    public string Feedback { get; init; } = "";

    /// <summary>The exit code of a command that places edits: 1 when one was not placed.</summary>
    [JsonIgnore]
    public int PlacedExitCode => UnanchoredEdits is null && UnrealisedClaims is null ? ExitCodes.Ok : ExitCodes.NotDone;

    [JsonIgnore]
    public int ExitCode => Pending > 0 || RequiresAttention ? ExitCodes.NotDone : ExitCodes.Ok;

    internal sealed record Item(ReviewItemKind Kind, string Message, ImmutableArray<string> ChangeIds, string? IntentId, string? EditId)
    {
        /// <summary>An accepted change without a reason.</summary>
        [JsonIgnore]
        public bool Settled { get; init; }

        [JsonIgnore]
        public bool RequiresAttention => Kind != ReviewItemKind.Pending && !Settled;
    }

    internal sealed record Reason(string Id, string Description, string? Rationale, string? Producer, ImmutableArray<string> Requires, IntentStatus Status, int Changes, ImmutableArray<EarlierReason>? EarlierReasons);

    /// <summary>What the reason was before a revision.</summary>
    internal sealed record EarlierReason(string Description, string? Rationale);

    internal sealed record Change(string Id, string? IntentId, ChangeState State, int Line, string Old, string New, string? By, DateTimeOffset? At, string? Comment);

    internal sealed record Claim(string Id, string IntentId, string Find, string Replace, UnrealisedClaimReason Reason, UnanchoredReason? AnchorFailure);

    public static ShowReport Create(ProposalStore store, string? encoding)
    {
        var proposal = store.Read();
        return Create(store, proposal, TextDocument.Read(store.Document, encoding).Text);
    }

    public static ShowReport Create(ProposalStore store, Proposal proposal, string text)
    {
        var view = ReviewView.From(proposal, []);
        var line = 1;
        var at = 0;
        var changes = proposal.Changes.Select(change =>
        {
            // The changes are in the order of the text: count on from the previous one.
            line += proposal.Base.AsSpan(at, Math.Max(0, change.Start - at)).Count('\n');
            at = Math.Max(at, change.Start);
            var shown = view.Shown[change.Id];
            return new Change(change.Id, change.IntentId, change.State, line, shown.Old, shown.New, change.Decision?.Actor, change.Decision?.At, change.Decision?.Comment);
        }).ToImmutableArray();
        var pending = changes.Where(change => change.State == ChangeState.Pending).Select(change => change.Id).ToHashSet(StringComparer.Ordinal);
        var items = view.Report!.Items
            .Select(item => new Item(item.Kind, item.Message, item.ChangeIds, item.IntentId, item.EditId)
            {
                Settled = item.Kind == ReviewItemKind.Unclaimed && !item.ChangeIds.Any(pending.Contains),
            })
            .OrderBy(item => item.Settled) // stable: the rest keeps the order of the report
            .ToImmutableArray();
        return new ShowReport
        {
            Document = store.Document,
            Proposal = store.Path,
            DocumentStatus = DocumentStatuses.Of(proposal, text),
            Pending = pending.Count,
            RequiresAttention = items.Any(item => item.RequiresAttention),
            Items = items,
            Intents = [.. proposal.Intents.Select(intent => new Reason(intent.Id, intent.Description, intent.Rationale, intent.Producer, intent.Requires, proposal.GetIntentStatus(intent.Id), changes.Count(change => change.IntentId == intent.Id),
                intent.EarlierReasons.IsEmpty ? null : [.. intent.EarlierReasons.Select(reason => new EarlierReason(reason.Description, reason.Rationale))]))],
            Changes = changes,
            Feedback = string.Join('\n', new[] { proposal.AnchorReport.ToFeedback(), proposal.GetRevisionFeedback() }.Where(text => text.Length > 0)),
            RevisionRequests = Parse(proposal.GetRevisionFeedbackJson(), "revisionRequests"),
            UnanchoredEdits = Parse(proposal.AnchorReport.ToFeedbackJson(), "unanchoredEdits"),
            UnrealisedClaims = proposal.UnrealisedClaims.IsEmpty ? null
                : [.. proposal.UnrealisedClaims.Select(claim => new Claim(claim.Claim.Id!, claim.Claim.IntentId, claim.Claim.Find, claim.Claim.Replace, claim.Reason, claim.AnchorFailure))],
        };
    }

    private static JsonArray? Parse(string json, string property)
        => JsonNode.Parse(json)![property]!.DeepClone().AsArray() is { Count: > 0 } items ? items : null;

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public string ToText()
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{Document}: {ReviewWords.Plural(Changes.Length, "change")}, {Pending} to decide.\n");
        text.Append(DocumentStatus switch
        {
            DocumentStatus.Matches => "The document matches the proposal.\n",
            DocumentStatus.Applied => "The document already has the accepted changes.\n",
            _ => $"The document changed after the proposal was made: rebase it in 'netdiff review {Document}'.\n",
        });
        Section("Needs attention", Items.Where(item => item.RequiresAttention).Select(item => item.Message));
        Section("Asked of the agent", RevisionRequests?.Select(request => $"{request!["target"]}: {request["comment"]}{(request["by"] is { } by ? $" (by {by})" : "")}") ?? []);
        Section("To decide", Items.Where(item => item.Kind == ReviewItemKind.Pending).Select(item => item.Message));
        Section("Accepted without a reason", Items.Where(item => item.Settled).Select(item => item.Message));
        Section("Reasons", Intents.Select(intent => $"{intent.Id}: {intent.Description} ({ReviewWords.Plural(intent.Changes, "change")}, {intent.Status})"
            + $"{(intent.Producer is null ? "" : $", from {intent.Producer}")}{(intent.Requires.IsEmpty ? "" : $", needs {string.Join(", ", intent.Requires)}")}{(intent.Rationale is null ? "" : $"\n      {intent.Rationale}")}{string.Concat((intent.EarlierReasons ?? []).Select(reason => $"\n      Before: {reason.Description}"))}"));
        Section("Changes", Changes.Select(change => $"{change.Id}, line {change.Line}: {ApplyOperation.Describe(new ShownChange(change.Old, change.New))}, {change.State}"
            + $"{(change.By is null ? "" : $" by {change.By}")}{(change.At is { } time ? $" on {time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}" : "")}{(change.Comment is null ? "" : $": {change.Comment}")}"));
        return text.ToString();

        void Section(string title, IEnumerable<string> lines)
        {
            var first = true;
            foreach (var line in lines)
            {
                text.Append(first ? $"\n{title}\n" : "").Append("  ").Append(line).Append('\n');
                first = false;
            }
        }
    }
}
