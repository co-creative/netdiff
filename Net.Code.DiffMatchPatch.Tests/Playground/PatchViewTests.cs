#nullable enable

using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Playground;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Patch tab's view model: patches from text 1 to text 2, applied to text 3.</summary>
public sealed class PatchViewTests
{
    [Test]
    public async Task The_originals_fuzzy_example()
    {
        var view = PatchView.Compute(new PatchInput(
            "The quick brown fox jumps over the lazy dog.",
            "That quick brown fox jumped over a lazy dog.",
            "The quick red rabbit jumps over the tired tiger."));

        await Assert.That(view.Result!.Text).IsEqualTo("That quick red rabbit jumped over a tired tiger.");
        await Assert.That(view.Result.Patches.Select(p => p.Status)).IsEquivalentTo([PatchApplyStatus.Fuzzy, PatchApplyStatus.Fuzzy], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Character_patches_are_the_ones_Patch_Compute_makes()
    {
        var input = new PatchInput("abc def", "abc xyz", "abc def");

        await Assert.That(PatchView.Compute(input).PatchText).IsEqualTo(Patch.Compute(input.A, input.B).ToText());
    }

    [Test]
    public async Task Word_patches_are_made_from_a_word_diff()
    {
        var input = new PatchInput("one two three", "one 2 three", "one two three") { Granularity = DiffGranularity.Word };

        var view = PatchView.Compute(input);

        var diffs = Diff.Compute(input.A, input.B, new DiffOptions { Granularity = DiffGranularity.Word, Timeout = DiffView.Timeout });
        await Assert.That(view.PatchText).IsEqualTo(Patch.FromDiffs(input.A, diffs).ToText());
        await Assert.That(view.Result!.Text).IsEqualTo("one 2 three");
    }

    [Test]
    public async Task A_patch_that_does_not_apply_has_its_reason_and_no_result_range()
    {
        var view = PatchView.Compute(new PatchInput("The quick brown fox.", "The slow brown fox.", "0123456789 0123456789"));

        var outcome = await Assert.That(view.Result!.Patches).HasSingleItem();
        await Assert.That(outcome.Status).IsEqualTo(PatchApplyStatus.Failed);
        await Assert.That(outcome.FailureReason).IsNotEqualTo(PatchFailureReason.None);
        await Assert.That(view.Segments).All(segment => segment.PatchIndex == null);
        await Assert.That(string.Concat(view.Segments.Select(s => s.Text))).IsEqualTo("0123456789 0123456789");
    }

    [Test]
    public async Task The_result_is_split_into_segments_by_the_result_range_of_each_patch()
    {
        var view = PatchView.Compute(new PatchInput("Hello world, hello moon.", "Hello World, hello Moon.", "Say: Hello world, hello moon."));

        await Assert.That(string.Concat(view.Segments.Select(s => s.Text))).IsEqualTo(view.Result!.Text);
        foreach (var outcome in view.Result.Patches.Where(p => p.ResultStart is not null))
        {
            var marked = string.Concat(view.Segments.Where(s => s.PatchIndex == outcome.PatchIndex).Select(s => s.Text));
            await Assert.That(marked).IsEqualTo(view.Result.Text.Substring(outcome.ResultStart!.Value, outcome.ResultLength!.Value));
        }

        await Assert.That(view.Segments).Contains(s => s.PatchIndex is not null);
    }

    [Test]
    public async Task Drift_and_score_are_reported_per_patch()
    {
        var view = PatchView.Compute(new PatchInput("abcdef ghijkl", "abcdef GHIJKL", "1234567890 abcdef ghijkl"));

        var outcome = await Assert.That(view.Result!.Patches).HasSingleItem();
        await Assert.That(outcome.Drift).IsEqualTo(11);
        await Assert.That(outcome.MatchScore).IsNotNull();
    }

    [Test]
    public async Task The_thresholds_are_passed_to_apply()
    {
        // A strict match threshold refuses the fuzzy match the default accepts.
        var input = new PatchInput(
            "The quick brown fox jumps over the lazy dog.",
            "That quick brown fox jumped over a lazy dog.",
            "The quick red rabbit jumps over the tired tiger.")
        { MatchThreshold = 0.05f };

        await Assert.That(PatchView.Compute(input).Result!.Patches).Contains(p => p.Status == PatchApplyStatus.Failed);
    }

    [Test]
    public async Task A_text_over_the_input_limit_is_not_computed()
    {
        var view = PatchView.Compute(new PatchInput("a", "b", new string('a', DiffView.InputLimit + 1)));

        await Assert.That(view.TooLarge).IsTrue();
        await Assert.That(view.Result).IsNull();
    }
}
