#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The playground's state in its address (design D10).</summary>
public sealed class PlaygroundLinkTests
{
    [Fact]
    public void No_parameters_open_the_diff_tab_with_its_sample()
    {
        var state = PlaygroundLink.Parse("");

        Assert.Equal((PlaygroundMode.Visual, VisualTab.Diff), (state.Mode, state.Tab));
        Assert.Equal(Samples.DefaultFor(VisualTab.Diff).A, state.Diff.A);
        Assert.Equal("", PlaygroundLink.ToQuery(state));
    }

    [Fact]
    public void An_unchanged_code_sample_is_linked_by_name()
    {
        var sample = Samples.All[^1];
        var state = PlaygroundState.Default with { Mode = PlaygroundMode.Code, Code = new CodeState(sample.Name, sample.Code) };

        var query = PlaygroundLink.ToQuery(state);

        Assert.Equal("?mode=code&sample=" + System.Uri.EscapeDataString(sample.Name), query);
        Assert.Equal(state.Code, PlaygroundLink.Parse(query).Code);
    }

    [Fact]
    public void Edited_code_round_trips()
    {
        var state = PlaygroundState.Default with { Mode = PlaygroundMode.Code, Code = new CodeState(null, "Console.WriteLine(\"é ✓\");\n") };

        var parsed = PlaygroundLink.Parse(PlaygroundLink.ToQuery(state));

        Assert.Equal(PlaygroundMode.Code, parsed.Mode);
        Assert.Equal(state.Code, parsed.Code);
    }

    [Fact]
    public void A_code_link_without_a_mode_opens_the_code_mode_and_names_the_sample_it_matches()
    {
        var sample = Samples.Default;

        var state = PlaygroundLink.Parse("?code=" + PlaygroundLink.Encode(sample.Code.Replace("\n", "\r\n")));

        Assert.Equal(PlaygroundMode.Code, state.Mode);
        Assert.Equal(new CodeState(sample.Name, sample.Code), state.Code);
    }

    [Theory]
    [InlineData("?mode=code&code=***")]
    [InlineData("?mode=code&code=AAAA")]
    [InlineData("?mode=code&sample=no/such-sample")]
    [InlineData("?mode=code")]
    public void A_broken_code_link_opens_the_default_sample(string query)
    {
        var state = PlaygroundLink.Parse(query);

        Assert.Equal(PlaygroundMode.Code, state.Mode);
        Assert.Equal(new CodeState(Samples.Default.Name, Samples.Default.Code), state.Code);
    }

    [Fact]
    public void An_edited_diff_round_trips_with_its_options()
    {
        var state = PlaygroundState.Default with
        {
            Diff = new DiffInput("one\ntwo\n", "one\n2\n") { Granularity = DiffGranularity.Line, Cleanup = DiffCleanup.None },
        };

        var query = PlaygroundLink.ToQuery(state);

        Assert.DoesNotContain("tab=", query);
        Assert.Contains("g=line", query);
        Assert.Contains("c=none", query);
        Assert.Equal(state.Diff, PlaygroundLink.Parse(query).Diff);
    }

    [Fact]
    public void Options_are_in_the_link_only_when_not_default()
    {
        var first = Samples.DefaultFor(VisualTab.Patch);
        var second = Samples.VisualFor(VisualTab.Patch).ElementAt(1);

        Assert.Equal("?tab=patch", PlaygroundLink.ToQuery(PlaygroundState.Default with { Tab = VisualTab.Patch, Patch = new PatchInput(first.A, first.B, first.C) }));
        Assert.Equal("?tab=patch&sample=" + second.Name, PlaygroundLink.ToQuery(PlaygroundState.Default with { Tab = VisualTab.Patch, Patch = new PatchInput(second.A, second.B, second.C) }));
    }

    [Fact]
    public void A_visual_sample_keeps_its_name_when_only_an_option_changes()
    {
        var sample = Samples.VisualFor(VisualTab.Diff).ElementAt(1);
        var state = PlaygroundState.Default with { Diff = new DiffInput(sample.A, sample.B) { Granularity = DiffGranularity.Word } };

        var query = PlaygroundLink.ToQuery(state);

        Assert.Equal("?sample=" + sample.Name + "&g=word", query);
        Assert.Equal(state.Diff, PlaygroundLink.Parse(query).Diff);
    }

    [Fact]
    public void An_edited_patch_round_trips_with_its_thresholds()
    {
        var state = PlaygroundState.Default with
        {
            Tab = VisualTab.Patch,
            Patch = new PatchInput("a b c", "a B c", "x a b c") { Granularity = DiffGranularity.Word, MatchThreshold = 0.3f, DeleteThreshold = 0.25f },
        };

        var parsed = PlaygroundLink.Parse(PlaygroundLink.ToQuery(state));

        Assert.Equal(VisualTab.Patch, parsed.Tab);
        Assert.Equal(state.Patch, parsed.Patch);
    }

    [Fact]
    public void Merge_resolutions_round_trip()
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

        Assert.Equal(VisualTab.Merge, parsed.Tab);
        Assert.Equal((state.Merge.Base, state.Merge.Ours, state.Merge.Theirs), (parsed.Merge.Base, parsed.Merge.Ours, parsed.Merge.Theirs));
        Assert.Equal((DiffGranularity.Word, false), (parsed.Merge.Granularity, parsed.Merge.AdjacentChangesConflict));
        Assert.Equal(state.Merge.Resolutions.OrderBy(p => p.Key), parsed.Merge.Resolutions.OrderBy(p => p.Key));
    }

    [Fact]
    public void Unknown_parameters_and_values_are_ignored()
    {
        var state = PlaygroundLink.Parse("?utm_source=x&tab=merge&g=sideways&mt=lots&r=9:q,x");

        Assert.Equal(VisualTab.Merge, state.Tab);
        Assert.Equal(Samples.DefaultFor(VisualTab.Merge).A, state.Merge.Base);
        Assert.Equal(DiffGranularity.Line, state.Merge.Granularity);
        Assert.Empty(state.Merge.Resolutions);
    }

    [Theory]
    [InlineData("?a=***&b=AAAA")]
    [InlineData("?a=SwQA")]
    [InlineData("?sample=no-such-sample")]
    public void A_broken_visual_link_opens_the_tabs_default(string query)
    {
        var state = PlaygroundLink.Parse(query);

        Assert.Equal(VisualTab.Diff, state.Tab);
        Assert.Equal((Samples.DefaultFor(VisualTab.Diff).A, Samples.DefaultFor(VisualTab.Diff).B), (state.Diff.A, state.Diff.B));
    }

    [Fact]
    public void An_unknown_tab_opens_the_diff_tab()
    {
        Assert.Equal(VisualTab.Diff, PlaygroundLink.Parse("?tab=nope").Tab);
    }

    [Fact]
    public void A_long_link_is_flagged()
    {
        var text = string.Concat(Enumerable.Range(0, 3000).Select(i => i.ToString("x5", System.Globalization.CultureInfo.InvariantCulture)));
        var state = PlaygroundState.Default with { Diff = new DiffInput(text, text + "!") };

        Assert.False(PlaygroundLink.IsLong(PlaygroundLink.ToQuery(PlaygroundState.Default)));
        Assert.True(PlaygroundLink.IsLong(PlaygroundLink.ToQuery(state)));
    }

    [Fact]
    public void The_encoding_is_utf8_raw_deflate_and_base64url()
    {
        var encoded = PlaygroundLink.Encode("?? é ✓ +/");

        Assert.DoesNotContain('=', encoded);
        Assert.DoesNotContain('+', encoded);
        Assert.DoesNotContain('/', encoded);
        Assert.True(PlaygroundLink.TryDecode(encoded, out var decoded));
        Assert.Equal("?? é ✓ +/", decoded);
    }

    [Fact]
    public void A_review_sample_with_decisions_round_trips()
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

        Assert.StartsWith("?tab=review&sample=" + sample.Name + "&d=", query);
        Assert.Equal((sample.A, sample.B), (parsed.Review.Base, parsed.Review.Edits));
        Assert.Equal(state.Review.Actions.AsEnumerable(), parsed.Review.Actions.AsEnumerable());
    }

    [Fact]
    public void An_edited_review_round_trips_with_its_options_brief_and_modified_text()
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

        Assert.Equal((state.Review.Base, state.Review.Edits), (parsed.Base, parsed.Edits));
        Assert.Equal((false, true, 0.3, true), (parsed.WhitespaceNormalization, parsed.Fuzzy, parsed.FuzzyThreshold, parsed.Applied));
        Assert.Equal(state.Review.Protect.AsEnumerable(), parsed.Protect.AsEnumerable());
        Assert.Equal(state.Review.Scope.AsEnumerable(), parsed.Scope.AsEnumerable());
        Assert.Equal(state.Review.Preserve.AsEnumerable(), parsed.Preserve.AsEnumerable());
        Assert.Equal(state.Review.Actions.AsEnumerable(), parsed.Actions.AsEnumerable());
    }

    [Fact]
    public void Decisions_on_unknown_ids_are_ignored_when_the_proposal_is_shown()
    {
        var sample = Samples.DefaultFor(VisualTab.Review);

        var state = PlaygroundLink.Parse("?tab=review&d=a:c99,zz:c1,a");

        Assert.Equal(sample.A, state.Review.Base);
        var action = Assert.Single(state.Review.Actions);
        Assert.Equal(new ReviewAction(ReviewActionKind.Accept, "c99"), action);
        Assert.Contains(action, ReviewView.Compute(state.Review).Ignored);
    }

    [Fact]
    public void Default_review_options_are_not_in_the_link()
    {
        var sample = Samples.DefaultFor(VisualTab.Review);

        Assert.Equal("?tab=review", PlaygroundLink.ToQuery(PlaygroundState.Default with { Tab = VisualTab.Review, Review = new ReviewInput(sample.A, sample.B) }));
    }
}
