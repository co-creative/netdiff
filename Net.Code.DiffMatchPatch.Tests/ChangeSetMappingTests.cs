using System;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetMappingTests
    {
        private static readonly ChangeSet Insertion = ChangeSet.Create(6, [new TextEdit(2, 0, "XY")]);
        private static readonly ChangeSet Deletion = ChangeSet.Create(6, [new TextEdit(1, 3, "")]);
        private static readonly ChangeSet Replacement = ChangeSet.Create(6, [new TextEdit(1, 3, "XY")]);

        // "The cat sat on the mat."
        private static readonly ChangeSet BlackCat = ChangeSet.Create(23, [new TextEdit(4, 0, "black ")]);

        [Theory]
        [InlineData(2, Association.Before, 2)]
        [InlineData(2, Association.After, 4)]
        [InlineData(4, Association.Before, 6)]
        [InlineData(1, Association.After, 1)]
        [InlineData(0, Association.Before, 0)]
        [InlineData(6, Association.After, 8)]
        public void InsertionAtOrAroundThePosition(int position, Association association, int expected)
            => Assert.Equal(new MappedPosition(expected, false), Insertion.MapPosition(position, association));

        [Theory]
        [InlineData(Association.Before)]
        [InlineData(Association.After)]
        public void PositionInsideADeletion(Association association)
            => Assert.Equal(new MappedPosition(1, true), Deletion.MapPosition(2, association));

        [Theory]
        [InlineData(Association.Before)]
        [InlineData(Association.After)]
        public void PositionAtTheEndOfADeletion(Association association)
            => Assert.Equal(new MappedPosition(1, false), Deletion.MapPosition(4, association));

        [Theory]
        [InlineData(1, Association.Before, 1, false)]
        [InlineData(1, Association.After, 3, false)]
        [InlineData(2, Association.Before, 1, true)]
        [InlineData(3, Association.After, 3, true)]
        [InlineData(4, Association.Before, 1, false)]
        [InlineData(4, Association.After, 3, false)]
        [InlineData(5, Association.Before, 4, false)]
        public void PositionsInAndAroundAReplacement(int position, Association association, int expected, bool deleted)
            => Assert.Equal(new MappedPosition(expected, deleted), Replacement.MapPosition(position, association));

        [Fact]
        public void PositionsThroughManyEdits()
        {
            var changes = ChangeSet.Create(10, [new TextEdit(1, 1, "AA"), new TextEdit(4, 2, ""), new TextEdit(8, 0, "BBB")]);
            // "abcdefghij" -> "aAAcdghBBBij"
            Assert.Equal(new MappedPosition(0, false), changes.MapPosition(0, Association.Before));
            Assert.Equal(new MappedPosition(4, false), changes.MapPosition(3, Association.Before));
            Assert.Equal(new MappedPosition(5, true), changes.MapPosition(5, Association.After));
            Assert.Equal(new MappedPosition(6, false), changes.MapPosition(7, Association.After));
            Assert.Equal(new MappedPosition(7, false), changes.MapPosition(8, Association.Before));
            Assert.Equal(new MappedPosition(10, false), changes.MapPosition(8, Association.After));
            Assert.Equal(new MappedPosition(12, false), changes.MapPosition(10, Association.Before));
        }

        [Fact]
        public void OutOfRangePositionsThrow()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Insertion.MapPosition(-1, Association.Before));
            Assert.Throws<ArgumentOutOfRangeException>(() => Insertion.MapPosition(7, Association.Before));
            Assert.Throws<ArgumentOutOfRangeException>(() => Insertion.MapPosition(1, (Association)5));
            Assert.Throws<ArgumentOutOfRangeException>(() => Insertion.MapRange(-1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Insertion.MapRange(1, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Insertion.MapRange(5, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => Insertion.MapRange(1, 0, (Association)5));
        }

        [Fact]
        public void ARangeThatMoves()
            => Assert.Equal(new MappedRange(25, 3, MappedRangeKind.Unchanged), BlackCat.MapRange(19, 3));

        [Fact]
        public void AnInsertionAtTheStartOfARange()
            => Assert.Equal(new MappedRange(10, 3, MappedRangeKind.Touched), BlackCat.MapRange(4, 3));

        [Fact]
        public void AnInsertionAtTheEndOfARange()
            => Assert.Equal(new MappedRange(0, 4, MappedRangeKind.Touched), BlackCat.MapRange(0, 4));

        [Fact]
        public void AnInsertionInsideARange()
            => Assert.Equal(new MappedRange(0, 13, MappedRangeKind.Modified), BlackCat.MapRange(0, 7));

        [Fact]
        public void ADeletedRange()
            => Assert.Equal(new MappedRange(4, 0, MappedRangeKind.Deleted), ChangeSet.Create(23, [new TextEdit(4, 4, "")]).MapRange(4, 3));

        [Fact]
        public void ARangeThatIsExactlyDeleted()
            => Assert.Equal(new MappedRange(4, 0, MappedRangeKind.Deleted), ChangeSet.Create(23, [new TextEdit(4, 3, "")]).MapRange(4, 3));

        [Fact]
        public void ARangeThatIsExactlyReplaced()
            => Assert.Equal(new MappedRange(4, 3, MappedRangeKind.Modified), ChangeSet.Create(23, [new TextEdit(4, 3, "dog")]).MapRange(4, 3));

        [Fact]
        public void ARangeInsideAReplacementCoversTheReplacement()
            => Assert.Equal(new MappedRange(1, 2, MappedRangeKind.Modified), Replacement.MapRange(2, 1));

        [Fact]
        public void ARangeOverlappingTheEndOfADeletion()
            => Assert.Equal(new MappedRange(1, 1, MappedRangeKind.Modified), Deletion.MapRange(3, 2));

        [Fact]
        public void ARangeCoveringSeveralEdits()
        {
            var changes = ChangeSet.Create(10, [new TextEdit(1, 1, "AA"), new TextEdit(4, 2, ""), new TextEdit(8, 0, "BBB")]);
            // "abcdefghij" -> "aAAcdghBBBij": "bcdefghi" (1, 8) becomes "AAcdghBBBi" (1, 10)
            Assert.Equal(new MappedRange(1, 10, MappedRangeKind.Modified), changes.MapRange(1, 8));
        }

        [Fact]
        public void EditsTouchingBothEndsOfARange()
        {
            var changes = ChangeSet.Create(10, [new TextEdit(1, 1, "AA"), new TextEdit(4, 2, "")]);
            // "abcdefghij" -> "aAAcdghij": "cd" (2, 2) becomes "cd" (3, 2)
            Assert.Equal(new MappedRange(3, 2, MappedRangeKind.Touched), changes.MapRange(2, 2));
        }

        [Theory]
        [InlineData(2, Association.Before, 2, MappedRangeKind.Touched)]
        [InlineData(2, Association.After, 4, MappedRangeKind.Touched)]
        [InlineData(3, Association.Before, 5, MappedRangeKind.Unchanged)]
        public void EmptyRangesAndAnInsertion(int start, Association association, int expected, MappedRangeKind kind)
            => Assert.Equal(new MappedRange(expected, 0, kind), Insertion.MapRange(start, 0, association));

        [Theory]
        [InlineData(1, Association.Before, 1, MappedRangeKind.Touched)]
        [InlineData(1, Association.After, 3, MappedRangeKind.Touched)]
        [InlineData(2, Association.Before, 1, MappedRangeKind.Modified)]
        [InlineData(2, Association.After, 3, MappedRangeKind.Modified)]
        [InlineData(4, Association.After, 3, MappedRangeKind.Touched)]
        [InlineData(5, Association.After, 4, MappedRangeKind.Unchanged)]
        public void EmptyRangesAndAReplacement(int start, Association association, int expected, MappedRangeKind kind)
            => Assert.Equal(new MappedRange(expected, 0, kind), Replacement.MapRange(start, 0, association));

        [Fact]
        public void EmptyRangeDefaultsToBefore()
            => Assert.Equal(new MappedRange(2, 0, MappedRangeKind.Touched), Insertion.MapRange(2, 0));

        [Fact]
        public void EmptyChangeSetLeavesRangesUnchanged()
            => Assert.Equal(new MappedRange(2, 3, MappedRangeKind.Unchanged), ChangeSet.Empty(6).MapRange(2, 3));
    }
}
