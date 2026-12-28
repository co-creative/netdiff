#nullable enable

using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The playground's state in its address (design D10).</summary>
public sealed class PlaygroundLinkTests
{
    [Test]
    public async Task No_parameters_open_the_diff_tab_with_its_sample()
    {
        var state = PlaygroundLink.Parse("");

        await Assert.That((state.Mode, state.Tab)).IsEqualTo((PlaygroundMode.Visual, VisualTab.Diff));
        await Assert.That(state.Diff.A).IsEqualTo(Samples.DefaultFor(VisualTab.Diff).A);
        await Assert.That(PlaygroundLink.ToQuery(state)).IsEqualTo("");
    }

    [Test]
    public async Task An_unchanged_code_sample_is_linked_by_name()
    {
        var sample = Samples.All[^1];
        var state = PlaygroundState.Default with { Mode = PlaygroundMode.Code, Code = new CodeState(sample.Name, sample.Code) };

        var query = PlaygroundLink.ToQuery(state);

        await Assert.That(query).IsEqualTo("?mode=code&sample=" + System.Uri.EscapeDataString(sample.Name));
        await Assert.That(PlaygroundLink.Parse(query).Code).IsEqualTo(state.Code);
    }

    [Test]
    public async Task Edited_code_round_trips()
    {
        var state = PlaygroundState.Default with { Mode = PlaygroundMode.Code, Code = new CodeState(null, "Console.WriteLine(\"é ✓\");\n") };

        var parsed = PlaygroundLink.Parse(PlaygroundLink.ToQuery(state));

        await Assert.That(parsed.Mode).IsEqualTo(PlaygroundMode.Code);
        await Assert.That(parsed.Code).IsEqualTo(state.Code);
    }

    [Test]
    public async Task A_code_link_without_a_mode_opens_the_code_mode_and_names_the_sample_it_matches()
    {
        var sample = Samples.Default;

        var state = PlaygroundLink.Parse("?code=" + PlaygroundLink.Encode(sample.Code.Replace("\n", "\r\n")));

        await Assert.That(state.Mode).IsEqualTo(PlaygroundMode.Code);
        await Assert.That(state.Code).IsEqualTo(new CodeState(sample.Name, sample.Code));
    }

    [Test]
    [Arguments("?mode=code&code=***")]
    [Arguments("?mode=code&code=AAAA")]
    [Arguments("?mode=code&sample=no/such-sample")]
    [Arguments("?mode=code")]
    public async Task A_broken_code_link_opens_the_default_sample(string query)
    {
        var state = PlaygroundLink.Parse(query);

        await Assert.That(state.Mode).IsEqualTo(PlaygroundMode.Code);
        await Assert.That(state.Code).IsEqualTo(new CodeState(Samples.Default.Name, Samples.Default.Code));
    }

    [Test]
    public async Task An_edited_diff_round_trips_with_its_options()
    {
        var state = PlaygroundState.Default with
        {
            Diff = new DiffInput("one\ntwo\n", "one\n2\n") { Granularity = DiffGranularity.Line, Cleanup = DiffCleanup.None },
        };

        var query = PlaygroundLink.ToQuery(state);

        await Assert.That(query).DoesNotContain("tab=");
        await Assert.That(query).Contains("g=line");
        await Assert.That(query).Contains("c=none");
        await Assert.That(PlaygroundLink.Parse(query).Diff).IsEqualTo(state.Diff);
    }

    [Test]
    public async Task Options_are_in_the_link_only_when_not_default()
    {
        var first = Samples.DefaultFor(VisualTab.Patch);
        var second = Samples.VisualFor(VisualTab.Patch).ElementAt(1);

        await Assert.That(PlaygroundLink.ToQuery(PlaygroundState.Default with { Tab = VisualTab.Patch, Patch = new PatchInput(first.A, first.B, first.C) })).IsEqualTo("?tab=patch");
        await Assert.That(PlaygroundLink.ToQuery(PlaygroundState.Default with { Tab = VisualTab.Patch, Patch = new PatchInput(second.A, second.B, second.C) })).IsEqualTo("?tab=patch&sample=" + second.Name);
    }

    [Test]
    public async Task A_visual_sample_keeps_its_name_when_only_an_option_changes()
    {
        var sample = Samples.VisualFor(VisualTab.Diff).ElementAt(1);
        var state = PlaygroundState.Default with { Diff = new DiffInput(sample.A, sample.B) { Granularity = DiffGranularity.Word } };

        var query = PlaygroundLink.ToQuery(state);

        await Assert.That(query).IsEqualTo("?sample=" + sample.Name + "&g=word");
        await Assert.That(PlaygroundLink.Parse(query).Diff).IsEqualTo(state.Diff);
    }

    [Test]
    public async Task An_edited_patch_round_trips_with_its_thresholds()
    {
        var state = PlaygroundState.Default with
        {
            Tab = VisualTab.Patch,
            Patch = new PatchInput("a b c", "a B c", "x a b c") { Granularity = DiffGranularity.Word, MatchThreshold = 0.3f, DeleteThreshold = 0.25f },
        };

        var parsed = PlaygroundLink.Parse(PlaygroundLink.ToQuery(state));

        await Assert.That(parsed.Tab).IsEqualTo(VisualTab.Patch);
        await Assert.That(parsed.Patch).IsEqualTo(state.Patch);
    }

    [Test]
    public async Task Merge_resolutions_round_trip()
    {
        var state = PlaygroundState.Default with
        {
            Tab = VisualTab.Merge,
            Merge = new MergeInput("a\nb\nc\nd\n", "A\nb\nC\nd\n", "a1\nb\nc1\nd\n")
            {
                AdjacentChangesConflict = false,
                Granularity = DiffGranularity.Word,
                Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty
                    .Add(0, new ConflictResolution(ConflictChoice.TheirsThenOurs))
                    .Add(1, new ConflictResolution(ConflictChoice.Text, "typed, with & and =\n")),
            },
        };

        var parsed = PlaygroundLink.Parse(PlaygroundLink.ToQuery(state));

        await Assert.That(parsed.Tab).IsEqualTo(VisualTab.Merge);
        await Assert.That((parsed.Merge.Base, parsed.Merge.Ours, parsed.Merge.Theirs)).IsEqualTo((state.Merge.Base, state.Merge.Ours, state.Merge.Theirs));
        await Assert.That((parsed.Merge.Granularity, parsed.Merge.AdjacentChangesConflict)).IsEqualTo((DiffGranularity.Word, false));
        await Assert.That(parsed.Merge.Resolutions.OrderBy(p => p.Key)).IsEquivalentTo(state.Merge.Resolutions.OrderBy(p => p.Key), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Unknown_parameters_and_values_are_ignored()
    {
        var state = PlaygroundLink.Parse("?utm_source=x&tab=merge&g=sideways&mt=lots&r=9:q,x");

        await Assert.That(state.Tab).IsEqualTo(VisualTab.Merge);
        await Assert.That(state.Merge.Base).IsEqualTo(Samples.DefaultFor(VisualTab.Merge).A);
        await Assert.That(state.Merge.Granularity).IsEqualTo(DiffGranularity.Line);
        await Assert.That(state.Merge.Resolutions).IsEmpty();
    }

    [Test]
    [Arguments("?a=***&b=AAAA")]
    [Arguments("?a=SwQA")]
    [Arguments("?sample=no-such-sample")]
    public async Task A_broken_visual_link_opens_the_tabs_default(string query)
    {
        var state = PlaygroundLink.Parse(query);

        await Assert.That(state.Tab).IsEqualTo(VisualTab.Diff);
        await Assert.That((state.Diff.A, state.Diff.B)).IsEqualTo((Samples.DefaultFor(VisualTab.Diff).A, Samples.DefaultFor(VisualTab.Diff).B));
    }

    [Test]
    public async Task An_unknown_tab_opens_the_diff_tab()
    {
        await Assert.That(PlaygroundLink.Parse("?tab=nope").Tab).IsEqualTo(VisualTab.Diff);
    }

    [Test]
    public async Task A_long_link_is_flagged()
    {
        var text = string.Concat(Enumerable.Range(0, 3000).Select(i => i.ToString("x5", System.Globalization.CultureInfo.InvariantCulture)));
        var state = PlaygroundState.Default with { Diff = new DiffInput(text, text + "!") };

        await Assert.That(PlaygroundLink.IsLong(PlaygroundLink.ToQuery(PlaygroundState.Default))).IsFalse();
        await Assert.That(PlaygroundLink.IsLong(PlaygroundLink.ToQuery(state))).IsTrue();
    }

    [Test]
    public async Task The_encoding_is_utf8_raw_deflate_and_base64url()
    {
        var encoded = PlaygroundLink.Encode("?? é ✓ +/");

        await Assert.That(encoded).DoesNotContain('=');
        await Assert.That(encoded).DoesNotContain('+');
        await Assert.That(encoded).DoesNotContain('/');
        await Assert.That(PlaygroundLink.TryDecode(encoded, out var decoded)).IsTrue();
        await Assert.That(decoded).IsEqualTo("?? é ✓ +/");
    }

    [Test]
    public async Task A_review_sample_with_decisions_round_trips()
    {
        var sample = Samples.VisualFor(VisualTab.Review).ElementAt(1);
        var state = PlaygroundState.Default with
        {
            Tab = VisualTab.Review,
            Review = new ReviewInput(sample.A, sample.B)
            {
                Actions = [new ReviewAction(ReviewActionKind.Split, "i1"), new ReviewAction(ReviewActionKind.Accept, "c1"), new ReviewAction(ReviewActionKind.Reject, "c2")],
            },
        };

        var query = PlaygroundLink.ToQuery(state);
        var parsed = PlaygroundLink.Parse(query);

        await Assert.That(query).StartsWith("?tab=review&sample=" + sample.Name + "&d=");
        await Assert.That((parsed.Review.Base, parsed.Review.Edits)).IsEqualTo((sample.A, sample.B));
        await Assert.That(parsed.Review.Actions.AsEnumerable()).IsEquivalentTo(state.Review.Actions.AsEnumerable(), CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_edited_review_round_trips_with_its_options_brief_and_modified_text()
    {
        var state = PlaygroundState.Default with
        {
            Tab = VisualTab.Review,
            Review = new ReviewInput("alpha beta", """{ "intents": [], "edits": [] }""")
            {
                WhitespaceNormalization = false,
                Fuzzy = true,
                FuzzyThreshold = 0.3,
                Protect = [new TextRange(0, 5), new TextRange(6, 2)],
                Scope = [new TextRange(0, 10)],
                Preserve = [new PreserveInput("dates", @"\d{4}-\d{2}"), new PreserveInput("with = and space", "a,b&c=d")],
                Actions = [new ReviewAction(ReviewActionKind.Modify, "c1", "new, text & more")],
                Applied = true,
            },
        };

        var parsed = PlaygroundLink.Parse(PlaygroundLink.ToQuery(state)).Review;

        await Assert.That((parsed.Base, parsed.Edits)).IsEqualTo((state.Review.Base, state.Review.Edits));
        await Assert.That((parsed.WhitespaceNormalization, parsed.Fuzzy, parsed.FuzzyThreshold, parsed.Applied)).IsEqualTo((false, true, 0.3, true));
        await Assert.That(parsed.Protect.AsEnumerable()).IsEquivalentTo(state.Review.Protect.AsEnumerable(), CollectionOrdering.Matching);
        await Assert.That(parsed.Scope.AsEnumerable()).IsEquivalentTo(state.Review.Scope.AsEnumerable(), CollectionOrdering.Matching);
        await Assert.That(parsed.Preserve.AsEnumerable()).IsEquivalentTo(state.Review.Preserve.AsEnumerable(), CollectionOrdering.Matching);
        await Assert.That(parsed.Actions.AsEnumerable()).IsEquivalentTo(state.Review.Actions.AsEnumerable(), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Decisions_on_unknown_ids_are_ignored_when_the_proposal_is_shown()
    {
        var sample = Samples.DefaultFor(VisualTab.Review);

        var state = PlaygroundLink.Parse("?tab=review&d=a:c99,zz:c1,a");

        await Assert.That(state.Review.Base).IsEqualTo(sample.A);
        var action = await Assert.That(state.Review.Actions).HasSingleItem();
        await Assert.That(action).IsEqualTo(new ReviewAction(ReviewActionKind.Accept, "c99"));
        await Assert.That(ReviewView.Compute(state.Review).Ignored).Contains(action);
    }

    [Test]
    public async Task Default_review_options_are_not_in_the_link()
    {
        var sample = Samples.DefaultFor(VisualTab.Review);

        await Assert.That(PlaygroundLink.ToQuery(PlaygroundState.Default with { Tab = VisualTab.Review, Review = new ReviewInput(sample.A, sample.B) })).IsEqualTo("?tab=review");
    }

    [Test]
    public async Task Later_rounds_round_trip_with_their_texts()
    {
        var input = PlaygroundState.DefaultReview with
        {
            Actions = [ReviewAction.Correct("[1]"), new ReviewAction(ReviewActionKind.Accept, "c1"), ReviewAction.Rebase("new\ntext"), ReviewAction.SecondAgent("{ }")],
        };

        var parsed = PlaygroundLink.Parse(PlaygroundLink.ToQuery(PlaygroundState.Default with { Tab = VisualTab.Review, Review = input })).Review;

        await Assert.That(parsed.Actions.AsEnumerable()).IsEquivalentTo(input.Actions.AsEnumerable(), CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_scenario_opens_with_its_brief_and_a_link_keeps_a_changed_one()
    {
        var opened = PlaygroundLink.Parse("?tab=review&sample=brief");
        await Assert.That(opened.Review.Protect).HasSingleItem();
        await Assert.That(opened.Review.Preserve).HasSingleItem();
        await Assert.That(PlaygroundLink.ToQuery(opened)).IsEqualTo("?tab=review&sample=brief");

        var cleared = PlaygroundLink.Parse(PlaygroundLink.ToQuery(opened with { Review = opened.Review with { Protect = [], Preserve = [] } }));
        await Assert.That(cleared.Review.Protect).IsEmpty();
        await Assert.That(cleared.Review.Preserve).IsEmpty();
    }

    [Test]
    public async Task Every_kind_of_step_survives_the_link()
    {
        ReviewAction[] steps = [.. Enum.GetValues<ReviewActionKind>().Select(kind => new ReviewAction(kind, "x1", ReviewAction.HasText(kind) ? "text" : ""))];
        var state = PlaygroundState.Default with { Tab = VisualTab.Review, Review = new ReviewInput("text", "{ }") { Actions = [.. steps] } };

        await Assert.That(PlaygroundLink.Parse(PlaygroundLink.ToQuery(state)).Review.Actions.ToArray()).IsEquivalentTo(steps);
    }
}
