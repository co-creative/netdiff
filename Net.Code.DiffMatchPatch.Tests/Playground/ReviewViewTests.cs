#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;

#pragma warning disable DMP0001

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Review tab's view model: an agent's edit document anchored in a base, reviewed and decided.</summary>
public sealed class ReviewViewTests
{
    private const string TwoEdits = """
        {
          "intents": [{ "id": "i1", "description": "Rename", "cohesion": "atomic" }],
          "edits": [
            { "intentId": "i1", "find": "alpha", "replace": "ALPHA" },
            { "intentId": "i1", "find": "omega", "replace": "OMEGA" }
          ]
        }
        """;

    [Test]
    public async Task An_ambiguous_edit_comes_first_in_the_report_and_in_the_feedback()
    {
        var view = ReviewView.Compute(new ReviewInput("one x two x three y", """
            {
              "intents": [{ "id": "i1", "description": "Change" }],
              "edits": [
                { "intentId": "i1", "find": "y", "replace": "Y" },
                { "intentId": "i1", "find": "x", "replace": "X" }
              ]
            }
            """));

        var items = view.Report!.Items;
        await Assert.That(items[0].Kind).IsEqualTo(ReviewItemKind.UnanchoredEdit);
        await Assert.That(items[0].EditId).IsEqualTo("e2");
        await Assert.That(items[^1].Kind).IsEqualTo(ReviewItemKind.Pending);
        await Assert.That((await Assert.That(view.Proposal!.UnanchoredEdits).HasSingleItem()).Reason).IsEqualTo(UnanchoredReason.Ambiguous);
        await Assert.That(view.Feedback).Contains("e2");
        await Assert.That(view.Feedback).Contains("line 1, column 5");
        await Assert.That(view.Feedback).Contains("line 1, column 11");
    }

    [Test]
    public async Task An_atomic_intent_is_accepted_as_a_whole_or_split_first()
    {
        var input = new ReviewInput("alpha beta omega", TwoEdits);
        var view = ReviewView.Compute(input);

        var refusal = view.Refusal(new ReviewAction(ReviewActionKind.Accept, "c1"));
        await Assert.That(refusal).IsEqualTo("The change 'c1' belongs to the atomic intent 'i1', which is decided as a whole; use AcceptIntent, or Split the intent.");
        await Assert.That(view.Refusal(new ReviewAction(ReviewActionKind.AcceptIntent, "i1"))).IsNull();

        var accepted = ReviewView.Compute(input with { Actions = [new ReviewAction(ReviewActionKind.AcceptIntent, "i1")] });
        foreach (var change in accepted.Proposal!.Changes)
            await Assert.That(change.State).IsEqualTo(ChangeState.Accepted);

        var split = ReviewView.Compute(input with { Actions = [new ReviewAction(ReviewActionKind.Split, "i1"), new ReviewAction(ReviewActionKind.Accept, "c1")] });
        await Assert.That(split.Proposal!.Changes.Select(c => c.State)).IsEquivalentTo([ChangeState.Accepted, ChangeState.Pending], CollectionOrdering.Matching);
        await Assert.That(split.Ignored).IsEmpty();
    }

    [Test]
    public async Task The_applied_text_is_marked_with_where_each_span_came_from()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Actions = [new ReviewAction(ReviewActionKind.Split, "i1"), new ReviewAction(ReviewActionKind.Accept, "c1")],
            Applied = true,
        });

        await Assert.That(view.Rendered!.Text).IsEqualTo("ALPHA beta omega");
        var fromChange = await Assert.That(view.Rendered.Spans).HasSingleItem(span => span.Origin is ChangeOrigin);
        var origin = (ChangeOrigin)fromChange.Origin;
        await Assert.That((origin.ChangeId, origin.IntentId)).IsEqualTo(("c1", "i1"));
        await Assert.That(view.Rendered.Text.Substring(fromChange.Start, fromChange.Length)).IsEqualTo("ALPHA");
        foreach (var span in view.Rendered.Spans.Where(span => span != fromChange))
            await Assert.That(span.Origin).IsTypeOf<BaseOrigin>();
    }

    [Test]
    public async Task The_preview_shows_pending_changes_as_proposed()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits));

        await Assert.That(view.Rendered!.Text).IsEqualTo("ALPHA beta OMEGA");
    }

    [Test]
    [Arguments("not json")]
    [Arguments("{ \"edits\": [ { \"intentId\": \"i1\" } ] }")]
    public async Task An_invalid_document_shows_its_errors_and_no_proposal(string document)
    {
        var view = ReviewView.Compute(new ReviewInput("text", document));

        await Assert.That(view.ParseErrors).IsNotEmpty();
        await Assert.That(view.Proposal).IsNull();
        await Assert.That(view.Report).IsNull();
    }

    [Test]
    public async Task An_edit_of_an_unknown_intent_is_unanchored()
    {
        var view = ReviewView.Compute(new ReviewInput("text", """{ "intents": [], "edits": [ { "intentId": "i9", "find": "text", "replace": "x" } ] }"""));

        await Assert.That((await Assert.That(view.Proposal!.UnanchoredEdits).HasSingleItem()).Reason).IsEqualTo(UnanchoredReason.UnknownIntent);
    }

    [Test]
    public async Task A_document_the_library_refuses_is_an_error_not_an_exception()
    {
        var view = ReviewView.Compute(new ReviewInput("text", """{ "intents": [{ "id": "i1", "description": "a" }, { "id": "i1", "description": "b" }], "edits": [] }"""));

        await Assert.That(view.Proposal).IsNull();
        await Assert.That(view.Error).Contains("i1");
    }

    [Test]
    public async Task Fuzzy_anchoring_is_an_option()
    {
        var input = new ReviewInput("The quick brown fox jumps.", """
            { "intents": [{ "id": "i1", "description": "x" }], "edits": [ { "intentId": "i1", "find": "quick brwn fox", "replace": "slow fox" } ] }
            """);

        await Assert.That(ReviewView.Compute(input).Proposal!.UnanchoredEdits).HasSingleItem();
        var fuzzy = ReviewView.Compute(input with { Fuzzy = true });
        await Assert.That((await Assert.That(fuzzy.Proposal!.Changes).HasSingleItem()).Origin!.Method).IsEqualTo(AnchorMethod.Fuzzy);
    }

    [Test]
    public async Task The_brief_comes_from_ranges_and_patterns()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Protect = [new TextRange(0, 5)],
            Preserve = [new PreserveInput("greek", "omega")],
        });

        await Assert.That(view.Report!.Items).Contains(item => item.Kind == ReviewItemKind.Protected && item.ChangeIds.Contains("c1"));
        await Assert.That(view.Report.Items).Contains(item => item.Kind == ReviewItemKind.PatternChanged && item.ChangeIds.Contains("c2"));
    }

    [Test]
    public async Task A_preserve_pattern_that_is_not_a_regular_expression_is_an_error()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits) { Preserve = [new PreserveInput("bad", "(")] });

        await Assert.That(view.Error).IsNotNull();
        await Assert.That(view.Error).Contains("bad");
        await Assert.That(view.Proposal).IsNotNull();
    }

    [Test]
    public async Task Actions_on_unknown_ids_or_refused_ones_are_ignored()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Actions = [new ReviewAction(ReviewActionKind.Accept, "c9"), new ReviewAction(ReviewActionKind.Accept, "c1"), new ReviewAction(ReviewActionKind.RejectIntent, "i1")],
        });

        await Assert.That(view.Ignored.Count()).IsEqualTo(2);
        foreach (var change in view.Proposal!.Changes)
            await Assert.That(change.State).IsEqualTo(ChangeState.Rejected);
    }

    [Test]
    public async Task Modify_takes_the_new_text()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Actions = [new ReviewAction(ReviewActionKind.Split, "i1"), new ReviewAction(ReviewActionKind.Modify, "c2", "Omega")],
            Applied = true,
        });

        await Assert.That(view.Rendered!.Text).IsEqualTo("alpha beta Omega");
    }

    [Test]
    [Arguments("The Buyer pays.", "Buyer", "Customer", "The |-Buyer|+Customer| pays.")]
    [Arguments("EUR 50,000.", "EUR 50,000", "EUR 100,000", "EUR |-50,000|+100,000|.")]
    [Arguments("at 8% a year", "8%", "5%", "at |-8%|+5%| a year")]
    [Arguments("one two", "one two", "one new two", "one |+new |two")]
    [Arguments("cats", "cats", "cat", "-cats|+cat")]
    [Arguments("a b c", "b ", "", "a |-b |c")]
    public async Task Changes_are_shown_in_place_as_whole_words(string text, string find, string replace, string expected)
    {
        var view = ReviewView.Compute(new ReviewInput(text, $$"""
            { "intents": [{ "id": "i1", "description": "x" }], "edits": [{ "intentId": "i1", "find": "{{find}}", "replace": "{{replace}}" }] }
            """));

        await Assert.That(Show(view)).IsEqualTo(expected);
    }

    [Test]
    public async Task A_rejected_change_shows_the_text_it_leaves()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits) { Actions = [new ReviewAction(ReviewActionKind.RejectIntent, "i1")] });

        await Assert.That(Show(view)).IsEqualTo("=alpha| beta |=omega");
    }

    [Test]
    [MethodDataSource(nameof(ReviewSamples))]
    public async Task The_pieces_without_insertions_are_the_base_and_without_deletions_the_result(string name)
    {
        var input = ReviewInput.From(Samples.FindVisual(VisualTab.Review, name)!);
        var view = ReviewView.Compute(input);

        await Assert.That(string.Concat(view.Pieces.Where(p => p.Kind != PieceKind.Inserted).Select(p => p.Text))).IsEqualTo(input.Base);
        if (view.Proposal!.ChoiceGroups.IsEmpty)
            await Assert.That(string.Concat(view.Pieces.Where(p => p.Kind != PieceKind.Deleted).Select(p => p.Text))).IsEqualTo(view.Proposal.Preview());
    }

    [Test]
    public async Task A_later_round_the_library_refuses_says_why_and_changes_nothing()
    {
        var input = new ReviewInput("alpha beta omega", TwoEdits);
        var view = ReviewView.Compute(input with
        {
            Actions = [ReviewAction.Correct("not json"), ReviewAction.Correct("""[{ "id": "e9", "intentId": "i1", "find": "beta", "replace": "x" }]"""), ReviewAction.SecondAgent("{")],
        });

        await Assert.That(view.Steps).All(step => step.Problem is { Length: > 0 });
        await Assert.That(view.Steps[1].Problem).Contains("e9");
        await Assert.That(view.Proposal!.Apply()).IsEqualTo(ReviewView.Compute(input).Proposal!.Apply());
    }

    [Test]
    public async Task The_second_agent_can_correct_its_edits_too()
    {
        const string answer = """{ "intents": [{ "id": "i1", "description": "d" }], "edits": [{ "intentId": "i1", "find": "nowhere", "replace": "x" }] }""";
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", answer)
        {
            Actions = [ReviewAction.SecondAgent(answer), ReviewAction.Correct("""[{ "id": "a2-e1", "intentId": "a2-i1", "find": "beta", "replace": "x" }]""")],
        });

        await Assert.That(view.Steps).All(step => step.Problem is null);
        await Assert.That(view.Steps[0].Note).Contains("1 edit without a place");
        await Assert.That(view.Proposal!.Preview()).IsEqualTo("alpha x omega");
        await Assert.That(view.Proposal.UnanchoredEdits.Select(unanchored => unanchored.Edit.Id!)).IsEquivalentTo(["e1"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_third_agent_gets_a_prefix_of_its_own()
    {
        var third = TwoEdits.Replace("ALPHA", "Alpha");
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits) { Actions = [ReviewAction.SecondAgent(TwoEdits), ReviewAction.SecondAgent(third)] });

        await Assert.That(view.Ignored).IsEmpty();
        await Assert.That(view.Proposal!.Intents.Select(intent => intent.Id)).IsEquivalentTo(["i1", "a2-i1", "a3-i1"], CollectionOrdering.Matching);
    }

    private static string Show(ReviewView view)
        => string.Join("|", view.Pieces.Select(piece => piece.Kind switch { PieceKind.Deleted => "-", PieceKind.Inserted => "+", PieceKind.Kept => "=", _ => "" } + piece.Text));

    public static IEnumerable<string> ReviewSamples()
    {
        var data = new List<string>();
        foreach (var sample in Samples.VisualFor(VisualTab.Review))
        {
            data.Add(sample.Name);
        }

        return data;
    }

    [Test]
    [MethodDataSource(nameof(ReviewSamples))]
    public async Task Every_corpus_sample_anchors_as_the_library_does(string name)
    {
        var sample = Samples.FindVisual(VisualTab.Review, name)!;
        var parsed = AgentEditJson.Parse(sample.B);
        var expected = Proposal.FromEdits(sample.A, parsed.Intents, parsed.Edits);

        var view = ReviewView.Compute(new ReviewInput(sample.A, sample.B));

        await Assert.That(view.ParseErrors).IsEmpty();
        await Assert.That(view.Error).IsNull();
        await Assert.That(view.Proposal!.Changes.Select(c => (c.Id, c.Start, c.Length, c.NewText))).IsEquivalentTo(expected.Changes.Select(c => (c.Id, c.Start, c.Length, c.NewText)), CollectionOrdering.Matching);
        await Assert.That(view.Proposal.UnanchoredEdits.Select(u => (u.Edit.Id, u.Reason))).IsEquivalentTo(expected.UnanchoredEdits.Select(u => (u.Edit.Id, u.Reason)), CollectionOrdering.Matching);
        await Assert.That(view.Feedback).IsEqualTo(expected.AnchorReport.ToFeedback());
    }
}
