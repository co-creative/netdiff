using Net.Code.DiffMatchPatch.Review;

// Round-trips a proposal through ProposalJson and parses agent edits in a native AOT build. Exits with 1 on a mismatch.

const string baseText = "The Buyer shall pay within 30 days. The Buyer may terminate.";

var parsed = AgentEditJson.Parse("""
    { "intents": [ { "id": "i1", "description": "Rename the Buyer", "cohesion": "divisible" },
                   { "id": "i2", "description": "Longer term" } ],
      "edits": [ { "intentId": "i1", "find": "Buyer", "replace": "Customer", "occurrence": "all" },
                 { "intentId": "i2", "find": "30 days", "replace": "45 days" },
                 { "intentId": "i2", "find": "60 days", "replace": "90 days" } ] }
    """);
Check(parsed.Errors.IsEmpty, "the agent edits parse without errors");

var proposal = Proposal.FromEdits(baseText, parsed.Intents, parsed.Edits)
    .Accept("c1", new DecisionMetadata("reviewer", DateTimeOffset.UnixEpoch, "fine"))
    .WithBrief(Brief.Empty with { Preserve = [new PreservePattern("numbers", @"\d+")] })
    .RequestRevision("i2", "Shorter", new DecisionMetadata("reviewer"))
    .Revise("i2", [new AgentEdit("i2", "30 days", "40 days")], new RevisedReason("Longer") { Rationale = "Asked" })
    .RequestRevision("c3", "Another word");
Check(proposal.UnanchoredEdits.Length == 1, "the third edit is unanchored");

var json = ProposalJson.Serialize(proposal);
var loaded = ProposalJson.Deserialize(json);
Check(loaded.Equals(proposal), "the proposal round-trips");
Check(loaded.GetIntent("i2").EarlierReasons.Length == 1, "the earlier reason is stored");
Check(ProposalJson.Serialize(loaded) == json, "the JSON round-trips");
Check(loaded.Review().Items.Length > 0, "the loaded proposal can be reviewed");
Check(proposal.AnchorReport.ToFeedbackJson().Contains("\"notFound\"", StringComparison.Ordinal), "the feedback is written");
Check(loaded.GetRevisionFeedbackJson().Contains("\"changeId\":\"c3\"", StringComparison.Ordinal), "the request for a revision is written");
Check(AgentEditJson.Schema.Contains("2020-12", StringComparison.Ordinal), "the schema is available");

Console.WriteLine("AOT smoke test passed.");
return 0;

static void Check(bool condition, string what)
{
    if (condition) return;
    Console.Error.WriteLine("AOT smoke test failed: " + what);
    Environment.Exit(1);
}
