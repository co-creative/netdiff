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
        await Workspace.RunWithInputAsync("""
            { "intents": [ { "id": "i2", "description": "A month", "producer": "legal-check" } ], "edits": [ { "intentId": "i2", "find": "30 days", "replace": "a month" } ] }
            """, "revise", path, "--as", "second");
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
            { "intents": [ { "id": "i2", "description": "Softer term" } ],
              "edits": [ { "id": "e1", "intentId": "i1", "find": "Buyer", "replace": "Customer", "occurrence": "all" },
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

            await Assert.That((await Workspace.RunWithInputAsync(OneEdit("30", "60", intentId: intentId).Replace("\"i1\"", "\"i2\"", StringComparison.Ordinal), "revise", path)).ExitCode).IsEqualTo(0);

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
            { "intents": [ { "id": "i2", "description": "Shorter term" } ],
              "edits": [ { "intentId": "c2", "find": "30", "replace": "60" }, { "intentId": "i2", "find": "signs", "replace": "agrees" } ] }
            """, "revise", path);

        await Assert.That((exitCode, error)).IsEqualTo((0, ""));
        await Assert.That(Stored(workspace).Changes.Where(change => change.IntentId == "i2").Select(change => change.NewText)).IsEquivalentTo(["60", "agrees"]);
    }

    private const string Answer = """ "edits": [ { "intentId": "i2", "find": "30 days", "replace": "21 days" } ] }""";

    [Test]
    public async Task An_answer_replaces_the_reason_and_show_has_the_earlier_one()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Workspace.RunWithInputAsync(Edits, "propose", path);
        Ask(workspace, "i2");

        var (exitCode, output, error) = await Workspace.RunWithInputAsync("""{ "intents": [ { "id": "i2", "description": "21 days", "rationale": "As asked." } ],""" + Answer, "revise", path, "--json");

        await Assert.That((exitCode, error)).IsEqualTo((0, ""));
        var intent = JsonDocument.Parse(output).RootElement.GetProperty("intents")[1];
        await Assert.That((intent.GetProperty("description").GetString(), intent.GetProperty("rationale").GetString())).IsEqualTo(("21 days", "As asked."));
        await Assert.That(intent.GetProperty("earlierReasons")[0].GetProperty("description").GetString()).IsEqualTo("Shorter term");
        await Assert.That((await Workspace.RunAsync("show", path)).Output).Contains("i2: 21 days").And.Contains("Before: Shorter term");
    }

    [Test]
    [Arguments("""{ """, "i2: Shorter term")]
    [Arguments("""{ "intents": [ { "id": "i2", "description": "x" }, { "id": "i1", "description": "y" } ],""", "'i1' can only change")]
    [Arguments("""{ "intents": [ { "id": "i2", "description": "x" }, { "id": "i7", "description": "y" } ],""", "no intent 'i7'")]
    [Arguments("""{ "intents": [ { "id": "i2", "description": "x" }, { "id": "i2", "description": "y" } ],""", "two reasons")]
    public async Task An_answer_without_a_fitting_reason_changes_nothing(string start, string message)
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Workspace.RunWithInputAsync(Edits, "propose", path);
        Ask(workspace, "i2");
        var before = workspace.Read("contract.md.proposal.json");

        var (exitCode, _, error) = await Workspace.RunWithInputAsync(start + Answer, "revise", path);

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(error).Contains(message).And.Contains("nothing was changed");
        await Assert.That(workspace.Read("contract.md.proposal.json")).IsEqualTo(before);
    }

    [Test]
    public async Task The_same_description_keeps_the_reason_with_its_rationale()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Workspace.RunWithInputAsync(Edits.Replace("\"Shorter term\"", "\"Shorter term\", \"rationale\": \"Cash flow\"", StringComparison.Ordinal), "propose", path);
        Ask(workspace, "i2");

        await Workspace.RunWithInputAsync("""{ "intents": [ { "id": "i2", "description": "Shorter term" } ],""" + Answer, "revise", path);

        var intent = Stored(workspace).GetIntent("i2");
        await Assert.That((intent.Rationale, intent.EarlierReasons.Length)).IsEqualTo(("Cash flow", 0));
    }

    [Test]
    public async Task The_reason_of_a_decided_intent_is_not_asked_for_and_stays()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", Contract);
        await Workspace.RunWithInputAsync("""
            { "intents": [ { "id": "i1", "description": "Rename", "cohesion": "divisible" } ],
              "edits": [ { "intentId": "i1", "find": "Buyer", "replace": "Customer", "occurrence": "all" } ] }
            """, "propose", path);
        var store = new ProposalStore(path);
        store.Update(json => ProposalJson.Serialize(store.Parse(json!).Accept("c1").RequestRevision("i1", "Other")));
        const string edit = """ "edits": [ { "intentId": "i1", "find": "Buyer", "after": " signs", "replace": "Client" } ] }""";

        var (exitCode, _, error) = await Workspace.RunWithInputAsync("""{ "intents": [ { "id": "i1", "description": "New names" } ],""" + edit, "revise", path);
        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(error).Contains("keep the reason").And.Contains("Nothing was changed");

        await Assert.That((await Workspace.RunWithInputAsync("{" + edit, "revise", path)).ExitCode).IsEqualTo(0);
        await Assert.That(Stored(workspace).GetIntent("i1").Description).IsEqualTo("Rename");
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
    public async Task Two_versions_of_an_agreement_are_compared_in_readable_changes()
    {
        const string From = "The Supplier may store the Client Data in any country in which it or its subcontractors operate.\n\nThe Supplier shall give notice within 72 hours of becoming aware of it.\n";
        const string To = "The Supplier may store the Client Data only in the European Economic Area.\n\nThe Supplier shall give notice within 48 hours of confirming it.\n";
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", From);
        var other = workspace.Write("new.md", To);

        await Workspace.RunWithInputAsync("""{ "intents": [ { "id": "i1", "description": "Data stays in Europe" } ], "edits": [ { "intentId": "i1", "find": "in any country in which it or its subcontractors operate", "replace": "only in the European Economic Area" } ] }""", "explain", path, other);

        await Assert.That(Stored(workspace).Changes.Select(change => (change.IntentId, change.NewText))).IsEquivalentTo(
            [("i1", "only in the European Economic Area"), (null, "48"), (null, "confirming")], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(Stored(workspace).Preview()).IsEqualTo(To);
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
