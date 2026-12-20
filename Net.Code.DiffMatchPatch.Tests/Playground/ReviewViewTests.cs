#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;
using Xunit;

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

    [Fact]
    public void An_ambiguous_edit_comes_first_in_the_report_and_in_the_feedback()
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
        Assert.Equal(ReviewItemKind.UnanchoredEdit, items[0].Kind);
        Assert.Equal("e2", items[0].EditId);
        Assert.Equal(ReviewItemKind.Pending, items[^1].Kind);
        Assert.Equal(UnanchoredReason.Ambiguous, Assert.Single(view.Proposal!.UnanchoredEdits).Reason);
        Assert.Contains("e2", view.Feedback);
        Assert.Contains("line 1, column 5", view.Feedback);
        Assert.Contains("line 1, column 11", view.Feedback);
    }

    [Fact]
    public void An_atomic_intent_is_accepted_as_a_whole_or_split_first()
    {
        var input = new ReviewInput("alpha beta omega", TwoEdits);
        var view = ReviewView.Compute(input);

        var refusal = view.Refusal(new ReviewAction(ReviewActionKind.Accept, "c1"));
        Assert.Equal("The change 'c1' belongs to the atomic intent 'i1', which is decided as a whole; use AcceptIntent, or Split the intent.", refusal);
        Assert.Null(view.Refusal(new ReviewAction(ReviewActionKind.AcceptIntent, "i1")));

        var accepted = ReviewView.Compute(input with { Actions = [new ReviewAction(ReviewActionKind.AcceptIntent, "i1")] });
        Assert.All(accepted.Proposal!.Changes, change => Assert.Equal(ChangeState.Accepted, change.State));

        var split = ReviewView.Compute(input with { Actions = [new ReviewAction(ReviewActionKind.Split, "i1"), new ReviewAction(ReviewActionKind.Accept, "c1")] });
        Assert.Equal([ChangeState.Accepted, ChangeState.Pending], split.Proposal!.Changes.Select(c => c.State));
        Assert.Empty(split.Ignored);
    }

    [Fact]
    public void The_applied_text_is_marked_with_where_each_span_came_from()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Actions = [new ReviewAction(ReviewActionKind.Split, "i1"), new ReviewAction(ReviewActionKind.Accept, "c1")],
            Applied = true,
        });

        Assert.Equal("ALPHA beta omega", view.Rendered!.Text);
        var fromChange = Assert.Single(view.Rendered.Spans, span => span.Origin is ChangeOrigin);
        var origin = (ChangeOrigin)fromChange.Origin;
        Assert.Equal(("c1", "i1"), (origin.ChangeId, origin.IntentId));
        Assert.Equal("ALPHA", view.Rendered.Text.Substring(fromChange.Start, fromChange.Length));
        Assert.All(view.Rendered.Spans.Where(span => span != fromChange), span => Assert.IsType<BaseOrigin>(span.Origin));
    }

    [Fact]
    public void The_preview_shows_pending_changes_as_proposed()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits));

        Assert.Equal("ALPHA beta OMEGA", view.Rendered!.Text);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{ \"edits\": [ { \"intentId\": \"i1\" } ] }")]
    public void An_invalid_document_shows_its_errors_and_no_proposal(string document)
    {
        var view = ReviewView.Compute(new ReviewInput("text", document));

        Assert.NotEmpty(view.ParseErrors);
        Assert.Null(view.Proposal);
        Assert.Null(view.Report);
    }

    [Fact]
    public void An_edit_of_an_unknown_intent_is_unanchored()
    {
        var view = ReviewView.Compute(new ReviewInput("text", """{ "intents": [], "edits": [ { "intentId": "i9", "find": "text", "replace": "x" } ] }"""));

        Assert.Equal(UnanchoredReason.UnknownIntent, Assert.Single(view.Proposal!.UnanchoredEdits).Reason);
    }

    [Fact]
    public void A_document_the_library_refuses_is_an_error_not_an_exception()
    {
        var view = ReviewView.Compute(new ReviewInput("text", """{ "intents": [{ "id": "i1", "description": "a" }, { "id": "i1", "description": "b" }], "edits": [] }"""));

        Assert.Null(view.Proposal);
        Assert.Contains("i1", view.Error);
    }

    [Fact]
    public void Fuzzy_anchoring_is_an_option()
    {
        var input = new ReviewInput("The quick brown fox jumps.", """
            { "intents": [{ "id": "i1", "description": "x" }], "edits": [ { "intentId": "i1", "find": "quick brwn fox", "replace": "slow fox" } ] }
            """);

        Assert.Single(ReviewView.Compute(input).Proposal!.UnanchoredEdits);
        var fuzzy = ReviewView.Compute(input with { Fuzzy = true });
        Assert.Equal(AnchorMethod.Fuzzy, Assert.Single(fuzzy.Proposal!.Changes).Origin!.Method);
    }

    [Fact]
    public void The_brief_comes_from_ranges_and_patterns()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Protect = [new TextRange(0, 5)],
            Preserve = [new PreserveInput("greek", "omega")],
        });

        Assert.Contains(view.Report!.Items, item => item.Kind == ReviewItemKind.Protected && item.ChangeIds.Contains("c1"));
        Assert.Contains(view.Report.Items, item => item.Kind == ReviewItemKind.PatternChanged && item.ChangeIds.Contains("c2"));
    }

    [Fact]
    public void A_preserve_pattern_that_is_not_a_regular_expression_is_an_error()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits) { Preserve = [new PreserveInput("bad", "(")] });

        Assert.NotNull(view.Error);
        Assert.Contains("bad", view.Error);
        Assert.NotNull(view.Proposal);
    }

    [Fact]
    public void Actions_on_unknown_ids_or_refused_ones_are_ignored()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Actions = [new ReviewAction(ReviewActionKind.Accept, "c9"), new ReviewAction(ReviewActionKind.Accept, "c1"), new ReviewAction(ReviewActionKind.RejectIntent, "i1")],
        });

        Assert.Equal(2, view.Ignored.Length);
        Assert.All(view.Proposal!.Changes, change => Assert.Equal(ChangeState.Rejected, change.State));
    }

    [Fact]
    public void Modify_takes_the_new_text()
    {
        var view = ReviewView.Compute(new ReviewInput("alpha beta omega", TwoEdits)
        {
            Actions = [new ReviewAction(ReviewActionKind.Split, "i1"), new ReviewAction(ReviewActionKind.Modify, "c2", "Omega")],
            Applied = true,
        });

        Assert.Equal("alpha beta Omega", view.Rendered!.Text);
    }

    public static TheoryData<string> ReviewSamples()
    {
        var data = new TheoryData<string>();
        foreach (var sample in Samples.VisualFor(VisualTab.Review))
        {
            data.Add(sample.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ReviewSamples))]
    public void Every_corpus_sample_anchors_as_the_library_does(string name)
    {
        var sample = Samples.FindVisual(VisualTab.Review, name)!;
        var parsed = AgentEditJson.Parse(sample.B);
        var expected = Proposal.FromEdits(sample.A, parsed.Intents, parsed.Edits);

        var view = ReviewView.Compute(new ReviewInput(sample.A, sample.B));

        Assert.Empty(view.ParseErrors);
        Assert.Null(view.Error);
        Assert.Equal(expected.Changes.Select(c => (c.Id, c.Start, c.Length, c.NewText)), view.Proposal!.Changes.Select(c => (c.Id, c.Start, c.Length, c.NewText)));
        Assert.Equal(expected.UnanchoredEdits.Select(u => (u.Edit.Id, u.Reason)), view.Proposal.UnanchoredEdits.Select(u => (u.Edit.Id, u.Reason)));
        Assert.Equal(expected.AnchorReport.ToFeedback(), view.Feedback);
    }
}
