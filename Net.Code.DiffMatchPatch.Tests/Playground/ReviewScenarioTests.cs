#nullable enable

using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;

#pragma warning disable DMP0001

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Review tab's scenarios show what they say (spec playground, "Review scenarios" and "Later rounds of a review").</summary>
public sealed class ReviewScenarioTests
{
    [Test]
    public async Task The_first_scenario_has_an_atomic_intent_one_that_requires_it_and_a_choice()
    {
        var view = ReviewView.Compute(Input("decide"));

        await Assert.That(view.Proposal!.UnanchoredEdits).IsEmpty();
        await Assert.That(view.Proposal.Changes.Count(change => change.IntentId == "rename")).IsEqualTo(3);
        await Assert.That(view.Refusal(new ReviewAction(ReviewActionKind.Accept, "c1"))).IsNotNull();
        await Assert.That(view.Refusal(new ReviewAction(ReviewActionKind.AcceptIntent, "terms"))).Contains("rename");
        await Assert.That((await Assert.That(view.Proposal.ChoiceGroups).HasSingleItem()).ChangeIds.Length).IsEqualTo(2);
        await Assert.That(PlaygroundState.DefaultReview.Base).IsEqualTo(ReviewScenarios.All[0].Base);
    }

    [Test]
    public async Task The_correction_places_every_edit()
    {
        var input = Input("correct");
        var before = ReviewView.Compute(input);
        await Assert.That(before.Proposal!.UnanchoredEdits.Select(edit => edit.Reason)).IsEquivalentTo([UnanchoredReason.Ambiguous, UnanchoredReason.NotFound], CollectionOrdering.Matching);

        var after = ReviewView.Compute(input with { Actions = [ReviewAction.Correct(Scenario("correct").Correction!)] });

        await Assert.That(after.Proposal!.UnanchoredEdits).IsEmpty();
        await Assert.That(after.Proposal.Changes.Length).IsEqualTo(3);
        await Assert.That(after.Steps[0].Note).IsEqualTo("2 edits placed; every edit now has its place.");
    }

    [Test]
    public async Task The_changed_text_keeps_decisions_and_shows_each_outcome()
    {
        var view = ReviewView.Compute(Input("text-changed") with
        {
            Actions = [new ReviewAction(ReviewActionKind.AcceptIntent, "rename"), ReviewAction.Rebase(Scenario("text-changed").NewBase!)],
        });

        await Assert.That(view.Steps[1].Note).IsEqualTo("3 changes kept, 1 change already in the new text, 1 change out of date.");
        await Assert.That(view.Proposal!.GetIntentStatus("rename")).IsEqualTo(IntentStatus.Accepted);
        await Assert.That(view.Proposal.Apply()).Contains("Second draft").And.Contains("The Customer shall pay each invoice within 45 days");
        await Assert.That(view.Shown[view.Proposal.Changes.Single(change => change.State == ChangeState.Stale).Id]).IsEqualTo(new ShownChange("at 8% per year", "at 5% per year"));
    }

    [Test]
    public async Task The_second_agent_adds_a_choice_where_the_two_disagree()
    {
        var view = ReviewView.Compute(Input("two-agents") with { Actions = [ReviewAction.SecondAgent(Scenario("two-agents").SecondAgent!)] });

        await Assert.That(view.Steps[0].Problem).IsNull();
        await Assert.That(view.Steps[0].Note).IsEqualTo("2 changes added, 3 the same as before, 1 conflict for you to choose.");
        var group = await Assert.That(view.Proposal!.ChoiceGroups).HasSingleItem();
        await Assert.That(group.ChangeIds.Select(id => (view.Shown[id].Old, view.Shown[id].New))).IsEquivalentTo([("30", "45"), ("30", "60")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_brief_flags_the_protected_clause_and_the_company_name()
    {
        var view = ReviewView.Compute(Input("brief"));

        await Assert.That(view.Report!.Items.Where(item => item.Kind != ReviewItemKind.Pending).Select(item => item.Kind))
            .IsEquivalentTo([ReviewItemKind.Protected, ReviewItemKind.PatternChanged]);
    }

    [Test]
    public async Task Without_a_text_of_a_scenario_the_correction_starts_from_the_edits_without_a_place()
    {
        var proposal = ReviewView.Compute(Input("correct")).Proposal!;

        var draft = AgentEditJson.Parse(ReviewSteps.CorrectionDraft(proposal));

        await Assert.That(draft.HasErrors).IsFalse();
        await Assert.That(draft.Edits).IsEquivalentTo(proposal.UnanchoredEdits.Select(unanchored => unanchored.Edit), CollectionOrdering.Matching);
        await Assert.That(AgentEditJson.Parse(ReviewSteps.AnswerDraft).HasErrors).IsFalse();
    }

    private static ReviewScenario Scenario(string name) => ReviewScenarios.All.Single(scenario => scenario.Name == name);

    private static ReviewInput Input(string name) => ReviewInput.From(Samples.FindVisual(VisualTab.Review, name)!);
}
