#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;

#pragma warning disable DMP0001

namespace Net.Code.DiffMatchPatch.Tests.Components;

/// <summary>The view of a proposal and the steps replayed on it, without the playground's JSON (add-review-app, design D3).</summary>
public sealed class ReviewViewFromProposalTests
{
    private const string Text = "alpha beta omega";

    private const string Edits = """
        {
          "intents": [{ "id": "i1", "description": "Rename", "cohesion": "atomic" }],
          "edits": [
            { "intentId": "i1", "find": "alpha", "replace": "ALPHA" },
            { "intentId": "i1", "find": "omega", "replace": "OMEGA" }
          ]
        }
        """;

    [Test]
    public async Task A_view_from_a_stored_proposal_equals_the_view_from_its_json()
    {
        ReviewAction[] steps = [new(ReviewActionKind.Split, "i1"), new(ReviewActionKind.Accept, "c1"), new(ReviewActionKind.Accept, "c9")];
        var fromJson = ReviewView.Compute(new ReviewInput(Text, Edits) { Actions = [.. steps] });
        var stored = ProposalJson.Deserialize(ProposalJson.Serialize(ReviewView.Compute(new ReviewInput(Text, Edits)).Proposal!));

        var fromStored = ReviewView.From(stored, [.. steps]);

        await Assert.That(fromStored.Proposal).IsEqualTo(fromJson.Proposal);
        await Assert.That(fromStored.Report).IsEqualTo(fromJson.Report);
        await Assert.That(fromStored.Feedback).IsEqualTo(fromJson.Feedback);
        await Assert.That(fromStored.Rendered!.Text).IsEqualTo(fromJson.Rendered!.Text);
        await Assert.That(fromStored.Steps.SequenceEqual(fromJson.Steps)).IsTrue();
        await Assert.That(fromStored.Pieces.SequenceEqual(fromJson.Pieces)).IsTrue();
        await Assert.That(fromStored.Shown.OrderBy(x => x.Key).SequenceEqual(fromJson.Shown.OrderBy(x => x.Key))).IsTrue();
    }

    [Test]
    public async Task Undo_is_the_view_without_the_last_step()
    {
        var start = ReviewView.Compute(new ReviewInput(Text, Edits)).Proposal!;
        var decided = ReviewView.From(start, [new(ReviewActionKind.AcceptIntent, "i1")]);

        await Assert.That(decided.Proposal!.Apply()).IsEqualTo("ALPHA beta OMEGA");
        await Assert.That(ReviewView.From(start, []).Proposal).IsEqualTo(start);
    }

    [Test]
    public async Task A_decision_is_stored_with_the_person_and_the_time()
    {
        var by = new DecisionMetadata("ann", new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero));
        var start = ReviewView.Compute(new ReviewInput(Text, Edits)).Proposal!;

        var view = ReviewView.From(start, [new(ReviewActionKind.AcceptIntent, "i1") { Decision = by }]);

        foreach (var change in view.Proposal!.Changes)
            await Assert.That(change.Decision).IsEqualTo(by);
    }

    [Test]
    [Arguments(ReviewActionKind.AcceptUnexplained, "One two THREE four", ChangeState.Accepted)]
    [Arguments(ReviewActionKind.RejectUnexplained, "one two three", ChangeState.Rejected)]
    public async Task The_unexplained_changes_are_decided_and_reopened_as_a_whole(ReviewActionKind kind, string applied, ChangeState state)
    {
        var by = new DecisionMetadata("ann");
        var start = Proposal.FromText("one two three", "One two THREE four", [], []);

        var decided = ReviewView.From(start, [ReviewAction.Unexplained(kind) with { Decision = by }]);
        await Assert.That(decided.Proposal!.Apply()).IsEqualTo(applied);
        await Assert.That(decided.Proposal.Changes.All(change => change.State == state && change.Decision == by)).IsTrue();
        await Assert.That(decided.Refusal(ReviewAction.Unexplained(kind))).IsNotNull();

        var reopened = ReviewView.From(start, [ReviewAction.Unexplained(kind), ReviewAction.Unexplained(ReviewActionKind.ReopenUnexplained)]);
        await Assert.That(reopened.Proposal).IsEqualTo(start);
    }

    [Test]
    public async Task Deciding_the_unexplained_changes_leaves_explained_ones_alone()
    {
        var start = Proposal.FromChanges("one two", [new Intent("i1", "Why")], [new ProposedChange("c1", "i1", 0, 3, "1"), new ProposedChange("c2", null, 4, 3, "2")]);

        var view = ReviewView.From(start, [ReviewAction.Unexplained(ReviewActionKind.AcceptUnexplained)]);

        await Assert.That(view.Proposal!.Apply()).IsEqualTo("one 2");
        await Assert.That(view.Proposal.GetChange("c1").State).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task A_request_waits_for_the_agent_until_it_is_withdrawn_or_decided()
    {
        var start = Proposal.FromEdits("one two", [new Intent("i1", "Count") { Producer = "drafter" }], [new AgentEdit("i1", "one", "1")]);
        var ask = new ReviewAction(ReviewActionKind.RequestRevision, "i1", "In words");

        var asked = ReviewView.From(start, [ask]);
        await Assert.That(asked.Proposal!.RevisionRequests.Single().Comment).IsEqualTo("In words");
        await Assert.That(asked.Refusal(new ReviewAction(ReviewActionKind.WithdrawRevision, "i1"))).IsNull();
        await Assert.That(ReviewView.From(start, [ask, new ReviewAction(ReviewActionKind.WithdrawRevision, "i1")]).Proposal).IsEqualTo(start);
        await Assert.That(ReviewView.From(start, [ask, new ReviewAction(ReviewActionKind.AcceptIntent, "i1")]).Proposal!.RevisionRequests).IsEmpty();

        var view = ReviewView.From(start, []);
        await Assert.That(view.Refusal(new ReviewAction(ReviewActionKind.WithdrawRevision, "i1"))).Contains("asked for");
        await Assert.That(view.Refusal(new ReviewAction(ReviewActionKind.RequestRevision, "i1", " "))).IsNotNull();
        await Assert.That(view.Refusal(new ReviewAction(ReviewActionKind.RequestRevision, "c9", "x"))).Contains("c9");
        var accepted = ReviewView.From(start, [new ReviewAction(ReviewActionKind.Accept, "c1")]);
        await Assert.That(accepted.Refusal(new ReviewAction(ReviewActionKind.RequestRevision, "c1", "x"))).Contains("reopen");
    }
}
