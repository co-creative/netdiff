using System.Text.Json;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

/// <summary>The commands of an agent: propose, revise and explain.</summary>
public sealed class AgentCommandTests
{
    private const string Contract = "The Buyer pays within 30 days.\nThe Buyer signs.\n";

    private const string Edits = """
        { "intents": [ { "id": "i1", "description": "Rename", "cohesion": "divisible" }, { "id": "i2", "description": "Shorter term", "producer": "legal-check" } ],
          "edits": [ { "intentId": "i1", "find": "Buyer", "after": " pays", "replace": "Customer" }, { "intentId": "i2", "find": "30 days", "replace": "14 days" } ] }
        """;

    private static Proposal Stored(Workspace workspace) => new ProposalStore(workspace.PathOf("contract.md")).Read();

    private static string OneEdit(string find, string replace, string? id = null, string intentId = "i1")
        => $$"""{ "intents": [ { "id": "i1", "description": "x" } ], "edits": [ { {{(id is null ? "" : $"\"id\": \"{id}\", ")}}"intentId": "{{intentId}}", "find": "{{find}}", "replace": "{{replace}}" } ] }""";

    private static void Ask(Workspace workspace, string target, string comment = "Softer wording")
    {
        var store = new ProposalStore(workspace.PathOf("contract.md"));
        store.Update(json => ProposalJson.Serialize(store.Parse(json!).RequestRevision(target, comment, new DecisionMetadata("ann"))));
    }

    [Test]
    public async Task Edits_from_standard_input_are_stored_and_the_document_stays()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);

        var (exitCode, output, error) = await Workspace.RunWithInputAsync("\uFEFF" + Edits, "propose", path);

        await Assert.That((exitCode, error)).IsEqualTo((0, ""));
        await Assert.That(output).Contains("2 changes, 2 to decide").And.Contains("netdiff review");
        await Assert.That(workspace.Read("contract.md")).IsEqualTo(Contract);
        await Assert.That(Stored(workspace).Changes.Select(change => change.NewText)).IsEquivalentTo(["Customer", "14"]);
    }

    [Test]
    public async Task An_edit_that_was_not_placed_gives_exit_code_1_and_feedback()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        var edits = workspace.Write("edits.json", OneEdit("Buyer", "Customer"));

        var (exitCode, output, _) = await Workspace.RunAsync("propose", path, "--edits", edits, "--json");
        var report = JsonDocument.Parse(output).RootElement;

        await Assert.That(exitCode).IsEqualTo(1);
        var edit = report.GetProperty("unanchoredEdits")[0];
        await Assert.That((edit.GetProperty("id").GetString(), edit.GetProperty("reason").GetString(), edit.GetProperty("candidates").GetArrayLength())).IsEqualTo(("e1", "ambiguous", 2));
        await Assert.That(report.GetProperty("stored").GetBoolean()).IsTrue();

        var (_, text, _) = await Workspace.RunWithInputAsync(OneEdit("Buyer", "Customer"), "propose", path, "--force");
        await Assert.That(text).Contains("To fix:");
    }

    [Test]
    public async Task A_stored_proposal_is_kept_unless_forced()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        var other = workspace.Write("other.md", Contract.Replace("30", "31", StringComparison.Ordinal));
        await Workspace.RunWithInputAsync(Edits, "propose", path);
        var before = workspace.Read("contract.md.proposal.json");

        foreach (var command in new string[][] { ["propose", path], ["explain", path, other] })
        {
            var (exitCode, _, error) = await Workspace.RunWithInputAsync(Edits, command);
            await Assert.That(exitCode).IsEqualTo(2);
            await Assert.That(error).Contains("revise");
            await Assert.That(workspace.Read("contract.md.proposal.json")).IsEqualTo(before);
        }

        await Assert.That((await Workspace.RunWithInputAsync(OneEdit("30", "60"), "propose", path, "--force")).ExitCode).IsEqualTo(0);
        await Assert.That(Stored(workspace).Changes).HasSingleItem();
    }

    [Test]
    [Arguments("not json", "$")]
    [Arguments("""{ "edits": [ { "intentId": "i1" } ] }""", "$.edits[0]")]
    [Arguments("""{ "intents": [], "edits": [] }""", "no edits")]
    [Arguments("""{ "intents": [ { "id": "i1" }, { "id": "i1" } ], "edits": [ { "intentId": "i1", "find": "30", "replace": "31" } ] }""", "Two intents")]
    public async Task A_mistake_in_the_json_stores_nothing(string json, string message)
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);

        var (exitCode, _, error) = await Workspace.RunWithInputAsync(json, "propose", path);

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(error).Contains(message);
        await Assert.That(workspace.Files).IsEquivalentTo(["contract.md"]);
    }

    [Test]
    public async Task The_producer_is_the_name_of_the_option_and_never_the_agents_claim()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);

        await Workspace.RunWithInputAsync(Edits, "propose", path);
        await Assert.That(Stored(workspace).Intents.All(intent => intent.Producer is null)).IsTrue();

        await Workspace.RunWithInputAsync(Edits, "propose", path, "--force", "--as", "drafter");
        await Assert.That(Stored(workspace).Intents.All(intent => intent.Producer == "drafter")).IsTrue();

        // Who revises an intent is its producer from then on; the others keep theirs.
        Ask(workspace, "i2");
        await Workspace.RunWithInputAsync(OneEdit("30 days", "a month", intentId: "i2"), "revise", path, "--as", "second");
        await Assert.That(Stored(workspace).Intents.Select(intent => intent.Producer!)).IsEquivalentTo(["drafter", "second"], TUnit.Assertions.Enums.CollectionOrdering.Matching);

        await Assert.That((await Workspace.RunWithInputAsync(Edits, "propose", path, "--force", "--as", " ")).ExitCode).IsEqualTo(2);
    }

    [Test]
    public async Task Line_feeds_become_the_line_endings_of_the_document()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", "One.\r\nTwo.\r\nThree.\r\n");

        var (exitCode, _, _) = await Workspace.RunWithInputAsync(OneEdit(@"One.\nTwo.", @"One.\nOne and a half.\nTwo!"), "propose", path);
        await Assert.That(exitCode).IsEqualTo(0);
        Ask(workspace, "i1");
        await Workspace.RunWithInputAsync(OneEdit(@"Two.\nThree.", @"2.\n2.5.\n3."), "revise", path);
        var store = new ProposalStore(path);
        store.Update(json => ProposalJson.Serialize(store.Parse(json!).AcceptIntent("i1")));
        await Workspace.RunAsync("apply", path);

        await Assert.That(workspace.Read("contract.md")).IsEqualTo("One.\r\n2.\r\n2.5.\r\n3.\r\n");
    }

    [Test]
    public async Task Line_feeds_stay_in_a_document_with_mixed_line_endings()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", "One.\r\nTwo.\nThree.\n");

        await Workspace.RunWithInputAsync(OneEdit(@"Two.\nThree.", @"2.\n3."), "propose", path);

        await Assert.That(Stored(workspace).Preview()).IsEqualTo("One.\r\n2.\n3.\n");
    }

    [Test]
    public async Task Revise_corrects_an_edit_and_answers_a_request_in_one_call()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Workspace.RunWithInputAsync(Edits.Replace("\"after\": \" pays\", ", "", StringComparison.Ordinal), "propose", path);
        Ask(workspace, "i2");

        var (exitCode, output, error) = await Workspace.RunWithInputAsync("""
            { "edits": [ { "id": "e1", "intentId": "i1", "find": "Buyer", "replace": "Customer", "occurrence": "all" },
                         { "intentId": "i2", "find": "30 days", "replace": "a reasonable period" } ] }
            """, "revise", path, "--json");

        await Assert.That((exitCode, error)).IsEqualTo((0, ""));
        await Assert.That(JsonDocument.Parse(output).RootElement.TryGetProperty("revisionRequests", out _)).IsFalse();
        await Assert.That(Stored(workspace).Preview()).IsEqualTo("The Customer pays within a reasonable period.\nThe Customer signs.\n");
    }

    [Test]
    public async Task A_request_about_a_change_is_answered_by_its_id_or_its_intent()
    {
        foreach (var intentId in new[] { "c2", "i2" })
        {
            using var workspace = new Workspace();
            var path = workspace.Write("contract.md", Contract);
            await Workspace.RunWithInputAsync(Edits, "propose", path);
            Ask(workspace, "c2");

            await Assert.That((await Workspace.RunWithInputAsync(OneEdit("30", "60", intentId: intentId), "revise", path)).ExitCode).IsEqualTo(0);

            await Assert.That(Stored(workspace).Changes.Select(change => (change.Id, change.IntentId!, change.NewText))).IsEquivalentTo([("c1", "i1", "Customer"), ("c3", "i2", "60")]);
        }
    }

    [Test]
    public async Task Answers_to_an_intent_and_to_one_of_its_changes_are_one_answer()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Workspace.RunWithInputAsync(Edits, "propose", path);
        Ask(workspace, "i2");
        Ask(workspace, "c2");

        var (exitCode, _, error) = await Workspace.RunWithInputAsync("""
            { "edits": [ { "intentId": "c2", "find": "30", "replace": "60" }, { "intentId": "i2", "find": "signs", "replace": "agrees" } ] }
            """, "revise", path);

        await Assert.That((exitCode, error)).IsEqualTo((0, ""));
        await Assert.That(Stored(workspace).Changes.Where(change => change.IntentId == "i2").Select(change => change.NewText)).IsEquivalentTo(["60", "agrees"]);
    }

    [Test]
    public async Task An_edit_that_answers_nothing_changes_nothing()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Assert.That((await Workspace.RunWithInputAsync(OneEdit("30", "60"), "revise", path)).ExitCode).IsEqualTo(2);
        await Workspace.RunWithInputAsync(Edits, "propose", path);
        await Assert.That((await Workspace.RunWithInputAsync(OneEdit("30", "60"), "revise", path)).Error).Contains("No revision was asked for");
        Ask(workspace, "i2");
        var before = workspace.Read("contract.md.proposal.json");

        var (exitCode, _, error) = await Workspace.RunWithInputAsync("""
            { "edits": [ { "intentId": "i2", "find": "30", "replace": "60" }, { "intentId": "i1", "find": "signs", "replace": "agrees" } ] }
            """, "revise", path);

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(error).Contains("'i1'").And.Contains("i2");
        await Assert.That(workspace.Read("contract.md.proposal.json")).IsEqualTo(before);
    }

    [Test]
    public async Task Explain_reports_what_no_reason_covers_and_what_did_not_happen()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", "The term is 30 days.\nThe amount is 500 euro.\n");
        var other = workspace.Write("new.md", "The term is 14 days.\nThe amount is 900 euro.\n");

        var (exitCode, output, _) = await Workspace.RunWithInputAsync("""
            { "intents": [ { "id": "i1", "description": "Shorter term" } ],
              "edits": [ { "intentId": "i1", "find": "30 days", "replace": "14 days" }, { "intentId": "i1", "find": "euro", "replace": "dollar" } ] }
            """, "explain", path, other, "--json");
        var report = JsonDocument.Parse(output).RootElement;

        await Assert.That(exitCode).IsEqualTo(1);
        var unexplained = report.GetProperty("changes").EnumerateArray().Where(change => !change.TryGetProperty("intentId", out _)).ToList();
        await Assert.That(unexplained.Select(change => change.GetProperty("new").GetString()!)).IsEquivalentTo(["900"]);
        var claim = report.GetProperty("unrealisedClaims")[0];
        await Assert.That((claim.GetProperty("find").GetString(), claim.GetProperty("reason").GetString())).IsEqualTo(("euro", "notInTarget"));
        await Assert.That(Stored(workspace).Preview()).IsEqualTo(workspace.Read("new.md"));
    }

    [Test]
    public async Task Show_reports_the_requests()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Workspace.RunWithInputAsync(Edits, "propose", path);
        Ask(workspace, "i2");

        var (_, text, _) = await Workspace.RunAsync("show", path);
        var (_, json, _) = await Workspace.RunAsync("show", path, "--json");

        await Assert.That(text).Contains("Asked of the agent\n  i2: Softer wording (by ann)");
        var report = JsonDocument.Parse(json).RootElement;
        var request = report.GetProperty("revisionRequests")[0];
        await Assert.That((request.GetProperty("target").GetString(), request.GetProperty("comment").GetString(), request.GetProperty("changes")[0].GetProperty("new").GetString())).IsEqualTo(("i2", "Softer wording", "14"));
        await Assert.That(report.TryGetProperty("stored", out _)).IsFalse();
    }
}
