#nullable enable

using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Playground;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Merge tab's view model: regions in base order, conflicts the reader resolves, the merged text.</summary>
public sealed class MergeViewTests
{
    private static readonly MergeInput Conflict = new("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");

    [Test]
    public async Task A_conflict_is_shown_and_there_is_no_merged_text()
    {
        var view = MergeView.Compute(Conflict);

        var conflict = await Assert.That(view.Result!.Regions).HasSingleItem(region => region.Kind == MergeRegionKind.Conflict);
        await Assert.That((conflict.OursText, conflict.TheirsText)).IsEqualTo(("B1\n", "B2\n"));
        await Assert.That(view.ConflictIndex(conflict)).IsEqualTo(0);
        await Assert.That(view.OpenConflicts).IsEqualTo(1);
        await Assert.That(view.Merged).IsNull();
    }

    [Test]
    [Arguments(ConflictChoice.Ours, "a\nB1\nc\n")]
    [Arguments(ConflictChoice.Theirs, "a\nB2\nc\n")]
    [Arguments(ConflictChoice.OursThenTheirs, "a\nB1\nB2\nc\n")]
    [Arguments(ConflictChoice.TheirsThenOurs, "a\nB2\nB1\nc\n")]
    public async Task Each_choice_resolves_the_conflict(ConflictChoice choice, string merged)
    {
        var view = MergeView.Compute(Conflict with { Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(0, new ConflictResolution(choice)) });

        await Assert.That(view.OpenConflicts).IsEqualTo(0);
        await Assert.That(view.Merged).IsEqualTo(merged);
    }

    [Test]
    public async Task A_typed_resolution_is_used_as_it_is()
    {
        var view = MergeView.Compute(Conflict with { Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(0, new ConflictResolution(ConflictChoice.Text, "both\n")) });

        await Assert.That(view.Merged).IsEqualTo("a\nboth\nc\n");
    }

    [Test]
    public async Task There_is_no_final_text_while_one_of_two_conflicts_is_open()
    {
        var input = new MergeInput("a\nb\nc\nd\ne\n", "a\nB1\nc\nD1\ne\n", "a\nB2\nc\nD2\ne\n")
        {
            Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(1, new ConflictResolution(ConflictChoice.Ours)),
        };

        var view = MergeView.Compute(input);

        await Assert.That(view.Result!.Conflicts.Length).IsEqualTo(2);
        await Assert.That(view.OpenConflicts).IsEqualTo(1);
        await Assert.That(view.Merged).IsNull();
    }

    [Test]
    public async Task Resolutions_of_conflicts_that_no_longer_exist_are_ignored()
    {
        var view = MergeView.Compute(Conflict with { Resolutions = ImmutableDictionary<int, ConflictResolution>.Empty.Add(0, new ConflictResolution(ConflictChoice.Theirs)).Add(5, new ConflictResolution(ConflictChoice.Ours)) });

        await Assert.That(view.Merged).IsEqualTo("a\nB2\nc\n");
    }

    [Test]
    public async Task Without_conflicts_the_merged_text_is_the_librarys()
    {
        var input = new MergeInput("a\nb\nc\n", "A\nb\nc\n", "a\nb\nC\n");

        var view = MergeView.Compute(input);

        await Assert.That(Merge.Compute(input.Base, input.Ours, input.Theirs).TryGetText(out var text)).IsTrue();
        await Assert.That(view.Merged).IsEqualTo(text);
        await Assert.That(view.OpenConflicts).IsEqualTo(0);
    }

    [Test]
    public async Task The_options_are_passed_to_merge()
    {
        var input = new MergeInput("a\nb\n", "A\nb\n", "a\nB\n");

        await Assert.That(MergeView.Compute(input).Result!.HasConflicts).IsTrue();
        await Assert.That(MergeView.Compute(input with { AdjacentChangesConflict = false }).Result!.HasConflicts).IsFalse();
        await Assert.That(input.Granularity).IsEqualTo(DiffGranularity.Line);
    }

    [Test]
    public async Task A_text_over_the_input_limit_is_not_computed()
    {
        var view = MergeView.Compute(new MergeInput(new string('a', DiffView.InputLimit + 1), "a", "a"));

        await Assert.That(view.TooLarge).IsTrue();
        await Assert.That(view.Result).IsNull();
    }
}
