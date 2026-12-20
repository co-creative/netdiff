#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Net.Code.DiffMatchPatch.Playground;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Merge tab's view model: regions in base order, conflicts the reader resolves, the merged text.</summary>
public sealed class MergeViewTests
{
    private static readonly MergeInput Conflict = new("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");

    [Fact]
    public void A_conflict_is_shown_and_there_is_no_merged_text()
    {
        var view = MergeView.Compute(Conflict);

        var conflict = Assert.Single(view.Result!.Regions, region => region.Kind == MergeRegionKind.Conflict);
        Assert.Equal(("B1\n", "B2\n"), (conflict.OursText, conflict.TheirsText));
        Assert.Equal(0, view.ConflictIndex(conflict));
        Assert.Equal(1, view.OpenConflicts);
        Assert.Null(view.Merged);
    }

    [Theory]
    [InlineData(ConflictChoice.Ours, "a\nB1\nc\n")]
    [InlineData(ConflictChoice.Theirs, "a\nB2\nc\n")]
    [InlineData(ConflictChoice.OursThenTheirs, "a\nB1\nB2\nc\n")]
    [InlineData(ConflictChoice.TheirsThenOurs, "a\nB2\nB1\nc\n")]
    public void Each_choice_resolves_the_conflict(ConflictChoice choice, string merged)
    {
        var view = MergeView.Compute(Conflict with { Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(0, new ConflictResolution(choice)) });

        Assert.Equal(0, view.OpenConflicts);
        Assert.Equal(merged, view.Merged);
    }

    [Fact]
    public void A_typed_resolution_is_used_as_it_is()
    {
        var view = MergeView.Compute(Conflict with { Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(0, new ConflictResolution(ConflictChoice.Text, "both\n")) });

        Assert.Equal("a\nboth\nc\n", view.Merged);
    }

    [Fact]
    public void There_is_no_final_text_while_one_of_two_conflicts_is_open()
    {
        var input = new MergeInput("a\nb\nc\nd\ne\n", "a\nB1\nc\nD1\ne\n", "a\nB2\nc\nD2\ne\n")
        {
            Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(1, new ConflictResolution(ConflictChoice.Ours)),
        };

        var view = MergeView.Compute(input);

        Assert.Equal(2, view.Result!.Conflicts.Length);
        Assert.Equal(1, view.OpenConflicts);
        Assert.Null(view.Merged);
    }

    [Fact]
    public void Resolutions_of_conflicts_that_no_longer_exist_are_ignored()
    {
        var view = MergeView.Compute(Conflict with { Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(0, new ConflictResolution(ConflictChoice.Theirs)).Add(5, new ConflictResolution(ConflictChoice.Ours)) });

        Assert.Equal("a\nB2\nc\n", view.Merged);
    }

    [Fact]
    public void Without_conflicts_the_merged_text_is_the_librarys()
    {
        var input = new MergeInput("a\nb\nc\n", "A\nb\nc\n", "a\nb\nC\n");

        var view = MergeView.Compute(input);

        Assert.True(Merge.Compute(input.Base, input.Ours, input.Theirs).TryGetText(out var text));
        Assert.Equal(text, view.Merged);
        Assert.Equal(0, view.OpenConflicts);
    }

    [Fact]
    public void The_options_are_passed_to_merge()
    {
        var input = new MergeInput("a\nb\n", "A\nb\n", "a\nB\n");

        Assert.True(MergeView.Compute(input).Result!.HasConflicts);
        Assert.False(MergeView.Compute(input with { AdjacentChangesConflict = false }).Result!.HasConflicts);
        Assert.Equal(DiffGranularity.Line, input.Granularity);
    }

    [Fact]
    public void A_text_over_the_input_limit_is_not_computed()
    {
        var view = MergeView.Compute(new MergeInput(new string('a', DiffView.InputLimit + 1), "a", "a"));

        Assert.True(view.TooLarge);
        Assert.Null(view.Result);
    }
}
