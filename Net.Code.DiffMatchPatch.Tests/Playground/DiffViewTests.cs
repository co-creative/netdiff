#nullable enable

using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Playground;

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Diff tab's view model: the library's results for two texts, at the granularity and cleanup chosen.</summary>
public sealed class DiffViewTests
{
    [Test]
    public async Task Word_granularity_marks_whole_words()
    {
        var view = DiffView.Compute(new DiffInput("The cat sat.", "The dog sat.") { Granularity = DiffGranularity.Word });

        await Assert.That(view.Diffs!.Value.AsEnumerable()).IsEquivalentTo([Diff.Equal("The "), Diff.Delete("cat"), Diff.Insert("dog"), Diff.Equal(" sat.")], CollectionOrdering.Matching);
        await Assert.That((view.EqualLength, view.DeletedLength, view.InsertedLength)).IsEqualTo((9, 3, 3));
    }

    [Test]
    [Arguments(DiffGranularity.Character, DiffCleanup.None)]
    [Arguments(DiffGranularity.Word, DiffCleanup.Semantic)]
    [Arguments(DiffGranularity.Line, DiffCleanup.Efficiency)]
    public async Task The_texts_are_as_the_library_writes_them(DiffGranularity granularity, DiffCleanup cleanup)
    {
        const string a = "one\ntwo three\nfour\n";
        const string b = "one\ntwo 3\nfour\nfive\n";

        var view = DiffView.Compute(new DiffInput(a, b) { Granularity = granularity, Cleanup = cleanup });

        var diffs = Diff.Compute(a, b, new DiffOptions { Granularity = granularity, Cleanup = cleanup, Timeout = DiffView.Timeout });
        await Assert.That(view.Diffs).IsEqualTo(diffs);
        await Assert.That(view.Delta).IsEqualTo(diffs.ToDelta());
        await Assert.That(view.PatchText).IsEqualTo(Patch.FromDiffs(a, diffs).ToText());
        var inline = granularity == DiffGranularity.Line ? DiffGranularity.Word : granularity;
        var unified = UnifiedDiff.Create(a, b, new UnifiedDiffOptions { InlineGranularity = inline });
        await Assert.That(view.Unified).IsEqualTo(unified);
        await Assert.That(view.UnifiedText).IsEqualTo(unified.ToText());
    }

    [Test]
    [Arguments(DiffGranularity.Character, "a")]
    [Arguments(DiffGranularity.Word, "cat")]
    [Arguments(DiffGranularity.Line, "cat")]
    public async Task The_unified_model_has_inline_changes_at_the_chosen_granularity(DiffGranularity granularity, string changed)
    {
        var view = DiffView.Compute(new DiffInput("a cat\n", "a cut\n") { Granularity = granularity });

        var deleted = view.Unified!.Hunks.Single().Lines.Single(line => line.Kind == DiffLineKind.Deleted);
        var change = await Assert.That(deleted.Changes).HasSingleItem();
        await Assert.That(deleted.Text.Substring(change.Start, change.Length)).IsEqualTo(changed);
    }

    [Test]
    public async Task A_text_over_the_input_limit_is_not_computed()
    {
        var view = DiffView.Compute(new DiffInput(new string('a', DiffView.InputLimit + 1), "a"));

        await Assert.That(view.TooLarge).IsTrue();
        await Assert.That(view.Diffs).IsNull();
        await Assert.That(view.Message).Contains(DiffView.InputLimit.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task The_diff_has_a_time_limit()
    {
        await Assert.That(DiffView.Timeout).IsNotNull();
        await Assert.That(DiffView.Timeout).IsNotEqualTo(System.TimeSpan.Zero);
    }

    [Test]
    public async Task Equal_texts_give_no_hunks_and_no_patches()
    {
        var view = DiffView.Compute(new DiffInput("same", "same"));

        await Assert.That(view.Unified!.Hunks).IsEmpty();
        await Assert.That(view.PatchText).IsEqualTo(string.Empty);
        await Assert.That((view.EqualLength, view.DeletedLength, view.InsertedLength)).IsEqualTo((4, 0, 0));
    }

    [Test]
    public async Task The_defaults_are_character_granularity_and_semantic_cleanup()
    {
        var input = new DiffInput("a", "b");

        await Assert.That((input.Granularity, input.Cleanup)).IsEqualTo((DiffGranularity.Character, DiffCleanup.Semantic));
    }
}
