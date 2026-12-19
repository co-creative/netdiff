using System;
using System.Linq;
using System.Threading;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    /// <summary>The scenarios of the three-way-merge capability.</summary>
    public class MergeTests
    {
        static string MergedText(MergeResult result)
        {
            Assert.True(result.TryGetText(out var text));
            return text!;
        }

        [Fact]
        public void RegionsCoverTheBase()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");

            Assert.Equal(3, result.Regions.Length);
            Assert.Equal(new MergeRegion(MergeRegionKind.Ours, 0, "a\n", "A\n", "a\n", 0, 0), result.Regions[0]);
            Assert.Equal(new MergeRegion(MergeRegionKind.Unchanged, 2, "b\nc\n", "b\nc\n", "b\nc\n", 2, 2), result.Regions[1]);
            Assert.Equal(new MergeRegion(MergeRegionKind.Theirs, 6, "d\n", "d\n", "D\n", 6, 6), result.Regions[2]);
            Assert.Equal("a\nb\nc\nd\n", string.Concat(result.Regions.Select(r => r.BaseText)));
        }

        [Fact]
        public void ChangesInDifferentPlacesMerge()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");

            Assert.False(result.HasConflicts);
            Assert.Empty(result.Conflicts);
            Assert.Equal("A\nb\nc\nD\n", MergedText(result));
        }

        [Theory]
        [InlineData("a\nb\nc\n", "a\nX\nc\nd\n")]
        [InlineData("", "a\n")]
        [InlineData("a\n", "")]
        [InlineData("same", "same")]
        public void OneSideUnchanged(string b, string theirs)
        {
            var result = Merge.Compute(b, b, theirs);

            Assert.False(result.HasConflicts);
            Assert.Equal(theirs, MergedText(result));
        }

        [Theory]
        [InlineData("a\nb\nc\n", "a\nX\nc\nd\n")]
        [InlineData("", "a\n")]
        [InlineData("a\n", "")]
        public void BothSidesEqual(string b, string x)
        {
            var result = Merge.Compute(b, x, x);

            Assert.False(result.HasConflicts);
            Assert.Equal(x, MergedText(result));
        }

        [Fact]
        public void BothSidesChangeTheSameLineDifferently()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");

            Assert.True(result.HasConflicts);
            var conflict = Assert.Single(result.Conflicts);
            Assert.Equal(MergeRegionKind.Conflict, conflict.Kind);
            Assert.Equal("b\n", conflict.BaseText);
            Assert.Equal("B1\n", conflict.OursText);
            Assert.Equal("B2\n", conflict.TheirsText);
            Assert.False(result.TryGetText(out var text));
            Assert.Null(text);
        }

        [Fact]
        public void CallerResolvesAConflict()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");

            Assert.Equal("a\nB2\nc\n", result.Resolve(c => c.TheirsText));
        }

        [Fact]
        public void IdenticalChangesOnBothSides()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB\nc\n", "a\nB\nc\n");

            Assert.False(result.HasConflicts);
            var changed = Assert.Single(result.Regions, r => r.Kind != MergeRegionKind.Unchanged);
            Assert.Equal(MergeRegionKind.Both, changed.Kind);
            Assert.Equal("a\nB\nc\n", MergedText(result));
        }

        [Fact]
        public void AdjacentChangesConflictByDefault()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "a\nB\nc\nd\n", "a\nb\nC\nd\n");

            var conflict = Assert.Single(result.Conflicts);
            Assert.Equal("b\nc\n", conflict.BaseText);
            Assert.Equal("B\nc\n", conflict.OursText);
            Assert.Equal("b\nC\n", conflict.TheirsText);
        }

        [Fact]
        public void AdjacentChangesMergeWhenAllowed()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "a\nB\nc\nd\n", "a\nb\nC\nd\n", new MergeOptions { AdjacentChangesConflict = false });

            Assert.False(result.HasConflicts);
            Assert.Equal("a\nB\nC\nd\n", MergedText(result));
        }

        [Fact]
        public void DifferentInsertionsAtTheSamePoint()
        {
            var result = Merge.Compute("a\nc\n", "a\nb1\nc\n", "a\nb2\nc\n", new MergeOptions { AdjacentChangesConflict = false });

            var conflict = Assert.Single(result.Conflicts);
            Assert.Equal(2, conflict.BaseStart);
            Assert.Equal(0, conflict.BaseLength);
            Assert.Equal("b1\n", conflict.OursText);
            Assert.Equal("b2\n", conflict.TheirsText);
        }

        [Fact]
        public void IdenticalInsertionsAtTheSamePoint()
        {
            var result = Merge.Compute("a\nc\n", "a\nb\nc\n", "a\nb\nc\n");

            Assert.False(result.HasConflicts);
            Assert.Equal("a\nb\nc\n", MergedText(result));
        }

        [Theory]
        [InlineData("a\nx\nb\nc\n", "x\nb\n", "a\nx\nB\nc\n")]
        [InlineData("a\nb\nx\nc\n", "b\nx\n", "a\nB\nx\nc\n")]
        public void InsertionTouchingAChangeOfTheOtherSide(string ours, string conflictOursText, string mergedWhenAllowed)
        {
            var result = Merge.Compute("a\nb\nc\n", ours, "a\nB\nc\n");

            var conflict = Assert.Single(result.Conflicts);
            Assert.Equal("b\n", conflict.BaseText);
            Assert.Equal(conflictOursText, conflict.OursText);
            Assert.Equal("B\n", conflict.TheirsText);

            var allowed = Merge.Compute("a\nb\nc\n", ours, "a\nB\nc\n", new MergeOptions { AdjacentChangesConflict = false });
            Assert.Equal(mergedWhenAllowed, MergedText(allowed));
            Assert.Equal(4, allowed.Regions.Length);
        }

        [Fact]
        public void AnInsertionComesBeforeAChangeAtTheSameOffset()
        {
            var options = new MergeOptions { AdjacentChangesConflict = false };
            var result = Merge.Compute("a\nb\nc\n", "a\nx\nb\nc\n", "a\nB\nc\n", options);
            var swapped = Merge.Compute("a\nb\nc\n", "a\nB\nc\n", "a\nx\nb\nc\n", options);

            Assert.Equal([MergeRegionKind.Unchanged, MergeRegionKind.Ours, MergeRegionKind.Theirs, MergeRegionKind.Unchanged], result.Regions.Select(r => r.Kind));
            Assert.Equal([MergeRegionKind.Unchanged, MergeRegionKind.Theirs, MergeRegionKind.Ours, MergeRegionKind.Unchanged], swapped.Regions.Select(r => r.Kind));
            Assert.Equal((2, 0), (result.Regions[1].BaseStart, result.Regions[1].BaseLength));
            Assert.Equal((2, 2), (result.Regions[2].BaseStart, result.Regions[2].BaseLength));
        }

        [Fact]
        public void DeletionAgainstAChange()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nc\n", "a\nB\nc\n");

            var conflict = Assert.Single(result.Conflicts);
            Assert.Equal("b\n", conflict.BaseText);
            Assert.Equal("", conflict.OursText);
            Assert.Equal("B\n", conflict.TheirsText);
        }

        [Fact]
        public void WordGranularityMergesChangesWithinALine()
        {
            var result = Merge.Compute("The cat sat on the mat.", "The black cat sat on the mat.", "The cat sat on the red mat.",
                new MergeOptions { Granularity = DiffGranularity.Word });

            Assert.False(result.HasConflicts);
            Assert.Equal("The black cat sat on the red mat.", MergedText(result));
        }

        [Fact]
        public void LineGranularityConflictsOnTheSameLine()
        {
            var result = Merge.Compute("The cat sat on the mat.", "The black cat sat on the mat.", "The cat sat on the red mat.");

            var conflict = Assert.Single(result.Conflicts);
            Assert.Equal("The cat sat on the mat.", conflict.BaseText);
            Assert.Equal(0, conflict.BaseStart);
            Assert.Single(result.Regions);
        }

        [Fact]
        public void CharacterGranularityMergesChangesInDifferentWords()
        {
            var result = Merge.Compute("The cat sat on the mat.", "The cat sat on a mat.", "The dog sat on the mat.",
                new MergeOptions { Granularity = DiffGranularity.Character });

            Assert.False(result.HasConflicts);
            Assert.Equal("The dog sat on a mat.", MergedText(result));
        }

        [Fact]
        public void SwappedSides()
        {
            var result = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");
            var swapped = Merge.Compute("a\nb\nc\n", "a\nB2\nc\n", "a\nB1\nc\n");

            var conflict = Assert.Single(result.Conflicts);
            var swappedConflict = Assert.Single(swapped.Conflicts);
            Assert.Equal("b\n", conflict.BaseText);
            Assert.Equal("b\n", swappedConflict.BaseText);
            Assert.Equal(conflict.OursText, swappedConflict.TheirsText);
            Assert.Equal(conflict.TheirsText, swappedConflict.OursText);
        }

        [Fact]
        public void CancelledMerge()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.ThrowsAny<OperationCanceledException>(() => Merge.Compute("a\nb\n", "a\nB\n", "A\nb\n", cancellationToken: cts.Token));
        }

        [Fact]
        public void OffsetsInOursAndTheirs()
        {
            var result = Merge.Compute("a\nb\nc\n", "x\ny\na\nb\nc\n", "a\nb\nc\nz\n");

            Assert.Equal<MergeRegion>(
            [
                new MergeRegion(MergeRegionKind.Ours, 0, "", "x\ny\n", "", 0, 0),
                new MergeRegion(MergeRegionKind.Unchanged, 0, "a\nb\nc\n", "a\nb\nc\n", "a\nb\nc\n", 4, 0),
                new MergeRegion(MergeRegionKind.Theirs, 6, "", "", "z\n", 10, 6),
            ], result.Regions);
        }

        [Fact]
        public void ChangeSetsOfBothSides()
        {
            var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");

            Assert.Equal(ChangeSet.Create(8, [new TextEdit(0, 2, "A\n")]), result.Ours);
            Assert.Equal(ChangeSet.Create(8, [new TextEdit(6, 2, "D\n")]), result.Theirs);
        }

        [Fact]
        public void ArgumentsAreValidated()
        {
            Assert.Throws<ArgumentNullException>("baseText", () => Merge.Compute(null!, "", ""));
            Assert.Throws<ArgumentNullException>("ours", () => Merge.Compute("", null!, ""));
            Assert.Throws<ArgumentNullException>("theirs", () => Merge.Compute("", "", null!));
            Assert.Throws<ArgumentOutOfRangeException>("options", () => Merge.Compute("", "", "", new MergeOptions { Granularity = (DiffGranularity)42 }));
        }
    }
}
