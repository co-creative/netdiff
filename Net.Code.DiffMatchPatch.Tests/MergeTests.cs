using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    /// <summary>The scenarios of the three-way-merge capability.</summary>
    public class MergeTests
    {
        static async Task<string> MergedText(MergeResult result)
        {
            await Assert.That(result.TryGetText(out var text)).IsTrue();
            return text!;
        }

        [Test]
        public async Task RegionsCoverTheBase()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");

            await Assert.That(result.Regions.Length).IsEqualTo(3);
            await Assert.That(result.Regions[0]).IsEqualTo(new MergeRegion(MergeRegionKind.Ours, 0, "a\n", "A\n", "a\n", 0, 0));
            await Assert.That(result.Regions[1]).IsEqualTo(new MergeRegion(MergeRegionKind.Unchanged, 2, "b\nc\n", "b\nc\n", "b\nc\n", 2, 2));
            await Assert.That(result.Regions[2]).IsEqualTo(new MergeRegion(MergeRegionKind.Theirs, 6, "d\n", "d\n", "D\n", 6, 6));
            await Assert.That(string.Concat(result.Regions.Select(r => r.BaseText))).IsEqualTo("a\nb\nc\nd\n");
        }

        [Test]
        public async Task ChangesInDifferentPlacesMerge()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");

            await Assert.That(result.HasConflicts).IsFalse();
            await Assert.That(result.Conflicts).IsEmpty();
            await Assert.That(MergedText(result)).IsEqualTo("A\nb\nc\nD\n");
        }

        [Test]
        [Arguments("a\nb\nc\n", "a\nX\nc\nd\n")]
        [Arguments("", "a\n")]
        [Arguments("a\n", "")]
        [Arguments("same", "same")]
        public async Task OneSideUnchanged(string b, string theirs)
        {
            var result = Merge.Compute(b, b, theirs);

            await Assert.That(result.HasConflicts).IsFalse();
            await Assert.That(MergedText(result)).IsEqualTo(theirs);
        }

        [Test]
        [Arguments("a\nb\nc\n", "a\nX\nc\nd\n")]
        [Arguments("", "a\n")]
        [Arguments("a\n", "")]
        public async Task BothSidesEqual(string b, string x)
        {
            var result = Merge.Compute(b, x, x);

            await Assert.That(result.HasConflicts).IsFalse();
            await Assert.That(MergedText(result)).IsEqualTo(x);
        }

        [Test]
        public async Task BothSidesChangeTheSameLineDifferently()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");

            await Assert.That(result.HasConflicts).IsTrue();
            var conflict = await Assert.That(result.Conflicts).HasSingleItem();
            await Assert.That(conflict.Kind).IsEqualTo(MergeRegionKind.Conflict);
            await Assert.That(conflict.BaseText).IsEqualTo("b\n");
            await Assert.That(conflict.OursText).IsEqualTo("B1\n");
            await Assert.That(conflict.TheirsText).IsEqualTo("B2\n");
            await Assert.That(result.TryGetText(out var text)).IsFalse();
            await Assert.That(text).IsNull();
        }

        [Test]
        public async Task CallerResolvesAConflict()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");

            await Assert.That(result.Resolve(c => c.TheirsText)).IsEqualTo("a\nB2\nc\n");
        }

        [Test]
        public async Task IdenticalChangesOnBothSides()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB\nc\n", "a\nB\nc\n");

            await Assert.That(result.HasConflicts).IsFalse();
            var changed = await Assert.That(result.Regions).HasSingleItem(r => r.Kind != MergeRegionKind.Unchanged);
            await Assert.That(changed.Kind).IsEqualTo(MergeRegionKind.Both);
            await Assert.That(MergedText(result)).IsEqualTo("a\nB\nc\n");
        }

        [Test]
        public async Task AdjacentChangesConflictByDefault()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "a\nB\nc\nd\n", "a\nb\nC\nd\n");

            var conflict = await Assert.That(result.Conflicts).HasSingleItem();
            await Assert.That(conflict.BaseText).IsEqualTo("b\nc\n");
            await Assert.That(conflict.OursText).IsEqualTo("B\nc\n");
            await Assert.That(conflict.TheirsText).IsEqualTo("b\nC\n");
        }

        [Test]
        public async Task AdjacentChangesMergeWhenAllowed()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "a\nB\nc\nd\n", "a\nb\nC\nd\n", new MergeOptions { AdjacentChangesConflict = false });

            await Assert.That(result.HasConflicts).IsFalse();
            await Assert.That(MergedText(result)).IsEqualTo("a\nB\nC\nd\n");
        }

        [Test]
        public async Task DifferentInsertionsAtTheSamePoint()
        {
            var result = Merge.Compute("a\nc\n", "a\nb1\nc\n", "a\nb2\nc\n", new MergeOptions { AdjacentChangesConflict = false });

            var conflict = await Assert.That(result.Conflicts).HasSingleItem();
            await Assert.That(conflict.BaseStart).IsEqualTo(2);
            await Assert.That(conflict.BaseLength).IsEqualTo(0);
            await Assert.That(conflict.OursText).IsEqualTo("b1\n");
            await Assert.That(conflict.TheirsText).IsEqualTo("b2\n");
        }

        [Test]
        public async Task IdenticalInsertionsAtTheSamePoint()
        {
            var result = Merge.Compute("a\nc\n", "a\nb\nc\n", "a\nb\nc\n");

            await Assert.That(result.HasConflicts).IsFalse();
            await Assert.That(MergedText(result)).IsEqualTo("a\nb\nc\n");
        }

        [Test]
        [Arguments("a\nx\nb\nc\n", "x\nb\n", "a\nx\nB\nc\n")]
        [Arguments("a\nb\nx\nc\n", "b\nx\n", "a\nB\nx\nc\n")]
        public async Task InsertionTouchingAChangeOfTheOtherSide(string ours, string conflictOursText, string mergedWhenAllowed)
        {
            var result = Merge.Compute("a\nb\nc\n", ours, "a\nB\nc\n");

            var conflict = await Assert.That(result.Conflicts).HasSingleItem();
            await Assert.That(conflict.BaseText).IsEqualTo("b\n");
            await Assert.That(conflict.OursText).IsEqualTo(conflictOursText);
            await Assert.That(conflict.TheirsText).IsEqualTo("B\n");

            var allowed = Merge.Compute("a\nb\nc\n", ours, "a\nB\nc\n", new MergeOptions { AdjacentChangesConflict = false });
            await Assert.That(MergedText(allowed)).IsEqualTo(mergedWhenAllowed);
            await Assert.That(allowed.Regions.Length).IsEqualTo(4);
        }

        [Test]
        public async Task AnInsertionComesBeforeAChangeAtTheSameOffset()
        {
            var options = new MergeOptions { AdjacentChangesConflict = false };
            var result = Merge.Compute("a\nb\nc\n", "a\nx\nb\nc\n", "a\nB\nc\n", options);
            var swapped = Merge.Compute("a\nb\nc\n", "a\nB\nc\n", "a\nx\nb\nc\n", options);

            await Assert.That(result.Regions.Select(r => r.Kind)).IsEquivalentTo([MergeRegionKind.Unchanged, MergeRegionKind.Ours, MergeRegionKind.Theirs, MergeRegionKind.Unchanged], CollectionOrdering.Matching);
            await Assert.That(swapped.Regions.Select(r => r.Kind)).IsEquivalentTo([MergeRegionKind.Unchanged, MergeRegionKind.Theirs, MergeRegionKind.Ours, MergeRegionKind.Unchanged], CollectionOrdering.Matching);
            await Assert.That((result.Regions[1].BaseStart, result.Regions[1].BaseLength)).IsEqualTo((2, 0));
            await Assert.That((result.Regions[2].BaseStart, result.Regions[2].BaseLength)).IsEqualTo((2, 2));
        }

        [Test]
        public async Task DeletionAgainstAChange()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nc\n", "a\nB\nc\n");

            var conflict = await Assert.That(result.Conflicts).HasSingleItem();
            await Assert.That(conflict.BaseText).IsEqualTo("b\n");
            await Assert.That(conflict.OursText).IsEqualTo("");
            await Assert.That(conflict.TheirsText).IsEqualTo("B\n");
        }

        [Test]
        public async Task WordGranularityMergesChangesWithinALine()
        {
            var result = Merge.Compute("The cat sat on the mat.", "The black cat sat on the mat.", "The cat sat on the red mat.",
                new MergeOptions { Granularity = DiffGranularity.Word });

            await Assert.That(result.HasConflicts).IsFalse();
            await Assert.That(MergedText(result)).IsEqualTo("The black cat sat on the red mat.");
        }

        [Test]
        public async Task LineGranularityConflictsOnTheSameLine()
        {
            var result = Merge.Compute("The cat sat on the mat.", "The black cat sat on the mat.", "The cat sat on the red mat.");

            var conflict = await Assert.That(result.Conflicts).HasSingleItem();
            await Assert.That(conflict.BaseText).IsEqualTo("The cat sat on the mat.");
            await Assert.That(conflict.BaseStart).IsEqualTo(0);
            await Assert.That(result.Regions).HasSingleItem();
        }

        [Test]
        public async Task CharacterGranularityMergesChangesInDifferentWords()
        {
            var result = Merge.Compute("The cat sat on the mat.", "The cat sat on a mat.", "The dog sat on the mat.",
                new MergeOptions { Granularity = DiffGranularity.Character });

            await Assert.That(result.HasConflicts).IsFalse();
            await Assert.That(MergedText(result)).IsEqualTo("The dog sat on a mat.");
        }

        [Test]
        public async Task SwappedSides()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");
            var swapped = Merge.Compute("a\nb\nc\n", "a\nB2\nc\n", "a\nB1\nc\n");

            var conflict = await Assert.That(result.Conflicts).HasSingleItem();
            var swappedConflict = await Assert.That(swapped.Conflicts).HasSingleItem();
            await Assert.That(conflict.BaseText).IsEqualTo("b\n");
            await Assert.That(swappedConflict.BaseText).IsEqualTo("b\n");
            await Assert.That(swappedConflict.TheirsText).IsEqualTo(conflict.OursText);
            await Assert.That(swappedConflict.OursText).IsEqualTo(conflict.TheirsText);
        }

        [Test]
        public async Task CancelledMerge()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.That(() => Merge.Compute("a\nb\n", "a\nB\n", "A\nb\n", cancellationToken: cts.Token)).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task OffsetsInOursAndTheirs()
        {
            var result = Merge.Compute("a\nb\nc\n", "x\ny\na\nb\nc\n", "a\nb\nc\nz\n");

            await Assert.That(result.Regions).IsEquivalentTo([
                new MergeRegion(MergeRegionKind.Ours, 0, "", "x\ny\n", "", 0, 0),
                new MergeRegion(MergeRegionKind.Unchanged, 0, "a\nb\nc\n", "a\nb\nc\n", "a\nb\nc\n", 4, 0),
                new MergeRegion(MergeRegionKind.Theirs, 6, "", "", "z\n", 10, 6),
            ], CollectionOrdering.Matching);
        }

        [Test]
        public async Task ChangeSetsOfBothSides()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");

            await Assert.That(result.Ours).IsEqualTo(ChangeSet.Create(8, [new TextEdit(0, 2, "A\n")]));
            await Assert.That(result.Theirs).IsEqualTo(ChangeSet.Create(8, [new TextEdit(6, 2, "D\n")]));
        }

        [Test]
        public void ArgumentsAreValidated()
        {
            Assert.ThrowsExactly<ArgumentNullException>("baseText", () => Merge.Compute(null!, "", ""));
            Assert.ThrowsExactly<ArgumentNullException>("ours", () => Merge.Compute("", null!, ""));
            Assert.ThrowsExactly<ArgumentNullException>("theirs", () => Merge.Compute("", "", null!));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>("options", () => Merge.Compute("", "", "", new MergeOptions { Granularity = (DiffGranularity)42 }));
        }
    }
}
