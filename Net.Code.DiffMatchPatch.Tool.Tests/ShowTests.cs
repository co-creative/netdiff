using System.Text.Json;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class ShowTests
{
    [Test]
    public async Task A_pending_intent_is_in_the_json_and_gives_exit_code_1()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("contract.md", "one two three four");
        workspace.Store("contract.md", Workspace.Example().Accept("c3", new DecisionMetadata("ann", new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero))));

        var (exitCode, output, error) = await Workspace.RunAsync("show", path, "--json");

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(error).IsEmpty();
        var report = JsonDocument.Parse(output).RootElement;
        var intent = report.GetProperty("intents")[0];
        await Assert.That((intent.GetProperty("id").GetString(), intent.GetProperty("status").GetString(), intent.GetProperty("changes").GetInt32())).IsEqualTo(("i1", "pending", 2));
        await Assert.That(report.GetProperty("documentStatus").GetString()).IsEqualTo("matches");
        await Assert.That(report.GetProperty("pending").GetInt32()).IsEqualTo(2);
        var decided = report.GetProperty("changes")[2];
        await Assert.That((decided.GetProperty("state").GetString(), decided.GetProperty("by").GetString())).IsEqualTo(("accepted", "ann"));
    }

    [Test]
    public async Task What_requires_attention_comes_first()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "one two three four");
        workspace.Store("a.md", Workspace.Example().WithBrief(new Brief { Protect = [new TextRange(8, 5)] }));

        var (_, json, _) = await Workspace.RunAsync("show", path, "--json");
        var (_, text, _) = await Workspace.RunAsync("show", path);

        var items = JsonDocument.Parse(json).RootElement.GetProperty("items");
        await Assert.That(items[0].GetProperty("kind").GetString()).IsEqualTo("protected");
        await Assert.That(items[1].GetProperty("kind").GetString()).IsEqualTo("pending");
        await Assert.That(text.IndexOf("Needs attention", StringComparison.Ordinal)).IsBetween(0, text.IndexOf("To decide", StringComparison.Ordinal));
        await Assert.That(text).Contains("Use digits").And.Contains("Shorter");
    }

    [Test]
    public async Task An_accepted_difference_of_two_files_is_listed_and_does_not_count()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "The Buyer pays.\n");
        var proposal = Proposal.FromText("The Buyer pays.\n", "The Customer pays.\n", [], []);
        var id = proposal.Changes.Single().Id;

        workspace.Store("a.md", proposal);
        await Assert.That((await Workspace.RunAsync("show", path)).Item1).IsEqualTo(1);

        workspace.Store("a.md", proposal.Accept(id));
        var (textCode, text, _) = await Workspace.RunAsync("show", path);
        var (jsonCode, json, _) = await Workspace.RunAsync("show", path, "--json");
        await Assert.That(textCode).IsEqualTo(0);
        await Assert.That(jsonCode).IsEqualTo(0);
        await Assert.That(text).Contains("Accepted without a reason");
        await Assert.That(text).DoesNotContain("Needs attention");
        await Assert.That(json).Contains("\"requiresAttention\": false");
        await Assert.That(json).Contains("none of its claims explains it");

        workspace.Store("a.md", proposal.Reject(id));
        await Assert.That((await Workspace.RunAsync("show", path)).Item1).IsEqualTo(0);
    }

    [Test]
    public async Task An_accepted_change_that_breaks_the_brief_still_requires_attention()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "The Buyer pays.\n");
        var brief = new Brief { Protect = [new TextRange(4, 5)] };
        var proposal = Proposal.FromText("The Buyer pays.\n", "The Customer pays.\n", [], []).WithBrief(brief);
        workspace.Store("a.md", proposal.Accept(proposal.Changes.Single().Id));

        var (exitCode, output, _) = await Workspace.RunAsync("show", path);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(output).Contains("Needs attention");
    }

    [Test]
    public async Task A_finished_review_gives_exit_code_0()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "one two three four");
        workspace.Store("a.md", Workspace.Example().AcceptIntent("i1").Reject("c3"));

        var (exitCode, output, _) = await Workspace.RunAsync("show", path);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output).Contains("0 to decide");
    }

    [Test]
    [Arguments("one two three four, five", "changed")]
    [Arguments("1 two 3 four", "applied")]
    public async Task It_says_whether_the_document_still_matches(string text, string status)
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", text);
        workspace.Store("a.md", Workspace.Example().AcceptIntent("i1").Reject("c3"));

        var (_, output, _) = await Workspace.RunAsync("show", path, "--json");

        await Assert.That(JsonDocument.Parse(output).RootElement.GetProperty("documentStatus").GetString()).IsEqualTo(status);
    }

    [Test]
    public async Task Without_a_proposal_it_names_the_file_it_looked_for()
    {
        using var workspace = new Workspace();
        var path = workspace.Write("notes.md", "text");

        var (exitCode, output, error) = await Workspace.RunAsync("show", path);

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(output).IsEmpty();
        await Assert.That(error).Contains("notes.md.proposal.json");
        await Assert.That(error.Trim()).DoesNotContain("\n");
    }

    [Test]
    [Arguments("{")]
    [Arguments("""{ "format": "dmp.proposal/9" }""")]
    public async Task An_invalid_proposal_gives_exit_code_2_and_one_message(string json)
    {
        using var workspace = new Workspace();
        var path = workspace.Write("a.md", "text");
        workspace.Write("a.md.proposal.json", json);

        var (exitCode, _, error) = await Workspace.RunAsync("show", path);

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(error).Contains("a.md.proposal.json");
    }

    [Test]
    [Arguments("show")]
    [Arguments("show", "a", "b")]
    [Arguments("frobnicate")]
    [Arguments("show", "missing.md", "--jsn")]
    [Arguments("review", "missing.md")]
    [Arguments("review", "missing.md", "--force")]
    [Arguments("apply", "missing.md")]
    public async Task A_wrong_argument_or_a_missing_file_gives_exit_code_2_and_one_message(params string[] args)
    {
        var (exitCode, output, error) = await Workspace.RunAsync(args);

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(output).IsEmpty();
        await Assert.That(error.Trim()).IsNotEmpty().And.DoesNotContain("\n");
    }
}
