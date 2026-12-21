#nullable enable

using System.Linq;
using Net.Code.DiffMatchPatch.Playground;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Patch tab's view model: patches from text 1 to text 2, applied to text 3.</summary>
public sealed class PatchViewTests
{
    [Fact]
    public void The_originals_fuzzy_example()
    {
        var view = PatchView.Compute(new PatchInput(
            "The quick brown fox jumps over the lazy dog.",
            "That quick brown fox jumped over a lazy dog.",
            "The quick red rabbit jumps over the tired tiger."));

        Assert.Equal("That quick red rabbit jumped over a tired tiger.", view.Result!.Text);
        Assert.Equal([PatchApplyStatus.Fuzzy, PatchApplyStatus.Fuzzy], view.Result.Patches.Select(p => p.Status));
    }

    [Fact]
    public void Character_patches_are_the_ones_Patch_Compute_makes()
    {
        var input = new PatchInput("abc def", "abc xyz", "abc def");

        Assert.Equal(Patch.Compute(input.A, input.B).ToText(), PatchView.Compute(input).PatchText);
    }

    [Fact]
    public void Word_patches_are_made_from_a_word_diff()
    {
        var input = new PatchInput("one two three", "one 2 three", "one two three") { Granularity = DiffGranularity.Word };

        var view = PatchView.Compute(input);

        var diffs = Diff.Compute(input.A, input.B, new DiffOptions { Granularity = DiffGranularity.Word, Timeout = DiffView.Timeout });
        Assert.Equal(Patch.FromDiffs(input.A, diffs).ToText(), view.PatchText);
        Assert.Equal("one 2 three", view.Result!.Text);
    }

    [Fact]
    public void A_patch_that_does_not_apply_has_its_reason_and_no_result_range()
    {
        var view = PatchView.Compute(new PatchInput("The quick brown fox.", "The slow brown fox.", "0123456789 0123456789"));

        var outcome = Assert.Single(view.Result!.Patches);
        Assert.Equal(PatchApplyStatus.Failed, outcome.Status);
        Assert.NotEqual(PatchFailureReason.None, outcome.FailureReason);
        Assert.All(view.Segments, segment => Assert.Null(segment.PatchIndex));
        Assert.Equal("0123456789 0123456789", string.Concat(view.Segments.Select(s => s.Text)));
    }

    [Fact]
    public void The_result_is_split_into_segments_by_the_result_range_of_each_patch()
    {
        var view = PatchView.Compute(new PatchInput("Hello world, hello moon.", "Hello World, hello Moon.", "Say: Hello world, hello moon."));

        Assert.Equal(view.Result!.Text, string.Concat(view.Segments.Select(s => s.Text)));
        foreach (var outcome in view.Result.Patches.Where(p => p.ResultStart is not null))
        {
            var marked = string.Concat(view.Segments.Where(s => s.PatchIndex == outcome.PatchIndex).Select(s => s.Text));
            Assert.Equal(view.Result.Text.Substring(outcome.ResultStart!.Value, outcome.ResultLength!.Value), marked);
        }

        Assert.Contains(view.Segments, s => s.PatchIndex is not null);
    }

    [Fact]
    public void Drift_and_score_are_reported_per_patch()
    {
        var view = PatchView.Compute(new PatchInput("abcdef ghijkl", "abcdef GHIJKL", "1234567890 abcdef ghijkl"));

        var outcome = Assert.Single(view.Result!.Patches);
        Assert.Equal(11, outcome.Drift);
        Assert.NotNull(outcome.MatchScore);
    }

    [Fact]
    public void The_thresholds_are_passed_to_apply()
    {
        // A strict match threshold refuses the fuzzy match the default accepts.
        var input = new PatchInput(
            "The quick brown fox jumps over the lazy dog.",
            "That quick brown fox jumped over a lazy dog.",
            "The quick red rabbit jumps over the tired tiger.")
        { MatchThreshold = 0.05f };

        Assert.Contains(PatchView.Compute(input).Result!.Patches, p => p.Status == PatchApplyStatus.Failed);
    }

    [Fact]
    public void A_text_over_the_input_limit_is_not_computed()
    {
        var view = PatchView.Compute(new PatchInput("a", "b", new string('a', DiffView.InputLimit + 1)));

        Assert.True(view.TooLarge);
        Assert.Null(view.Result);
    }
}
