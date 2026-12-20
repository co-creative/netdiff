#nullable enable

using System.Linq;
using Net.Code.DiffMatchPatch.Playground;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Diff tab's view model: the library's results for two texts, at the granularity and cleanup chosen.</summary>
public sealed class DiffViewTests
{
    [Fact]
    public void Word_granularity_marks_whole_words()
    {
        var view = DiffView.Compute(new DiffInput("The cat sat.", "The dog sat.") { Granularity = DiffGranularity.Word });

        Assert.Equal([Diff.Equal("The "), Diff.Delete("cat"), Diff.Insert("dog"), Diff.Equal(" sat.")], view.Diffs!.Value.AsEnumerable());
        Assert.Equal((9, 3, 3), (view.EqualLength, view.DeletedLength, view.InsertedLength));
    }

    [Theory]
    [InlineData(DiffGranularity.Character, DiffCleanup.None)]
    [InlineData(DiffGranularity.Word, DiffCleanup.Semantic)]
    [InlineData(DiffGranularity.Line, DiffCleanup.Efficiency)]
    public void The_texts_are_as_the_library_writes_them(DiffGranularity granularity, DiffCleanup cleanup)
    {
        const string a = "one\ntwo three\nfour\n";
        const string b = "one\ntwo 3\nfour\nfive\n";

        var view = DiffView.Compute(new DiffInput(a, b) { Granularity = granularity, Cleanup = cleanup });

        var diffs = Diff.Compute(a, b, new DiffOptions { Granularity = granularity, Cleanup = cleanup, Timeout = DiffView.Timeout });
        Assert.Equal(diffs, view.Diffs);
        Assert.Equal(diffs.ToDelta(), view.Delta);
        Assert.Equal(Patch.FromDiffs(a, diffs).ToText(), view.PatchText);
        var inline = granularity == DiffGranularity.Line ? DiffGranularity.Word : granularity;
        var unified = UnifiedDiff.Create(a, b, new UnifiedDiffOptions { InlineGranularity = inline });
        Assert.Equal(unified, view.Unified);
        Assert.Equal(unified.ToText(), view.UnifiedText);
    }

    [Theory]
    [InlineData(DiffGranularity.Character, "a")]
    [InlineData(DiffGranularity.Word, "cat")]
    [InlineData(DiffGranularity.Line, "cat")]
    public void The_unified_model_has_inline_changes_at_the_chosen_granularity(DiffGranularity granularity, string changed)
    {
        var view = DiffView.Compute(new DiffInput("a cat\n", "a cut\n") { Granularity = granularity });

        var deleted = view.Unified!.Hunks.Single().Lines.Single(line => line.Kind == DiffLineKind.Deleted);
        var change = Assert.Single(deleted.Changes);
        Assert.Equal(changed, deleted.Text.Substring(change.Start, change.Length));
    }

    [Fact]
    public void A_text_over_the_input_limit_is_not_computed()
    {
        var view = DiffView.Compute(new DiffInput(new string('a', DiffView.InputLimit + 1), "a"));

        Assert.True(view.TooLarge);
        Assert.Null(view.Diffs);
        Assert.Contains(DiffView.InputLimit.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), view.Message);
    }

    [Fact]
    public void The_diff_has_a_time_limit()
    {
        Assert.NotNull(DiffView.Timeout);
        Assert.NotEqual(System.TimeSpan.Zero, DiffView.Timeout);
    }

    [Fact]
    public void Equal_texts_give_no_hunks_and_no_patches()
    {
        var view = DiffView.Compute(new DiffInput("same", "same"));

        Assert.Empty(view.Unified!.Hunks);
        Assert.Equal(string.Empty, view.PatchText);
        Assert.Equal((4, 0, 0), (view.EqualLength, view.DeletedLength, view.InsertedLength));
    }

    [Fact]
    public void The_defaults_are_character_granularity_and_semantic_cleanup()
    {
        var input = new DiffInput("a", "b");

        Assert.Equal((DiffGranularity.Character, DiffCleanup.Semantic), (input.Granularity, input.Cleanup));
    }
}
