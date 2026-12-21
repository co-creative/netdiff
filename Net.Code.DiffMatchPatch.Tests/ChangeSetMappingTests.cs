using System;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetMappingTests
    {
        private static readonly ChangeSet Insertion = ChangeSet.Create(6, [new TextEdit(2, 0, "XY")]);
        private static readonly ChangeSet Deletion = ChangeSet.Create(6, [new TextEdit(1, 3, "")]);
        private static readonly ChangeSet Replacement = ChangeSet.Create(6, [new TextEdit(1, 3, "XY")]);

        // "The cat sat on the mat."
        private static readonly ChangeSet BlackCat = ChangeSet.Create(23, [new TextEdit(4, 0, "black ")]);

        [Test]
        [Arguments(2, Association.Before, 2)]
        [Arguments(2, Association.After, 4)]
        [Arguments(4, Association.Before, 6)]
        [Arguments(1, Association.After, 1)]
        [Arguments(0, Association.Before, 0)]
        [Arguments(6, Association.After, 8)]
        public async Task InsertionAtOrAroundThePosition(int position, Association association, int expected)
            => await Assert.That(Insertion.MapPosition(position, association)).IsEqualTo(new MappedPosition(expected, false));

        [Test]
        [Arguments(Association.Before)]
        [Arguments(Association.After)]
        public async Task PositionInsideADeletion(Association association)
            => await Assert.That(Deletion.MapPosition(2, association)).IsEqualTo(new MappedPosition(1, true));

        [Test]
        [Arguments(Association.Before)]
        [Arguments(Association.After)]
        public async Task PositionAtTheEndOfADeletion(Association association)
            => await Assert.That(Deletion.MapPosition(4, association)).IsEqualTo(new MappedPosition(1, false));

        [Test]
        [Arguments(1, Association.Before, 1, false)]
        [Arguments(1, Association.After, 3, false)]
        [Arguments(2, Association.Before, 1, true)]
        [Arguments(3, Association.After, 3, true)]
        [Arguments(4, Association.Before, 1, false)]
        [Arguments(4, Association.After, 3, false)]
        [Arguments(5, Association.Before, 4, false)]
        public async Task PositionsInAndAroundAReplacement(int position, Association association, int expected, bool deleted)
            => await Assert.That(Replacement.MapPosition(position, association)).IsEqualTo(new MappedPosition(expected, deleted));

        [Test]
        public async Task PositionsThroughManyEdits()
        {
            var changes = ChangeSet.Create(10, [new TextEdit(1, 1, "AA"), new TextEdit(4, 2, ""), new TextEdit(8, 0, "BBB")]);
            // "abcdefghij" -> "aAAcdghBBBij"
            await Assert.That(changes.MapPosition(0, Association.Before)).IsEqualTo(new MappedPosition(0, false));
            await Assert.That(changes.MapPosition(3, Association.Before)).IsEqualTo(new MappedPosition(4, false));
            await Assert.That(changes.MapPosition(5, Association.After)).IsEqualTo(new MappedPosition(5, true));
            await Assert.That(changes.MapPosition(7, Association.After)).IsEqualTo(new MappedPosition(6, false));
            await Assert.That(changes.MapPosition(8, Association.Before)).IsEqualTo(new MappedPosition(7, false));
            await Assert.That(changes.MapPosition(8, Association.After)).IsEqualTo(new MappedPosition(10, false));
            await Assert.That(changes.MapPosition(10, Association.Before)).IsEqualTo(new MappedPosition(12, false));
        }

        [Test]
        public void OutOfRangePositionsThrow()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Insertion.MapPosition(-1, Association.Before));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Insertion.MapPosition(7, Association.Before));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Insertion.MapPosition(1, (Association)5));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Insertion.MapRange(-1, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Insertion.MapRange(1, -1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Insertion.MapRange(5, 2));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Insertion.MapRange(1, 0, (Association)5));
        }

        [Test]
        public async Task ARangeThatMoves()
            => await Assert.That(BlackCat.MapRange(19, 3)).IsEqualTo(new MappedRange(25, 3, MappedRangeKind.Unchanged));

        [Test]
        public async Task AnInsertionAtTheStartOfARange()
            => await Assert.That(BlackCat.MapRange(4, 3)).IsEqualTo(new MappedRange(10, 3, MappedRangeKind.Touched));

        [Test]
        public async Task AnInsertionAtTheEndOfARange()
            => await Assert.That(BlackCat.MapRange(0, 4)).IsEqualTo(new MappedRange(0, 4, MappedRangeKind.Touched));

        [Test]
        public async Task AnInsertionInsideARange()
            => await Assert.That(BlackCat.MapRange(0, 7)).IsEqualTo(new MappedRange(0, 13, MappedRangeKind.Modified));

        [Test]
        public async Task ADeletedRange()
            => await Assert.That(ChangeSet.Create(23, [new TextEdit(4, 4, "")]).MapRange(4, 3)).IsEqualTo(new MappedRange(4, 0, MappedRangeKind.Deleted));

        [Test]
        public async Task ARangeThatIsExactlyDeleted()
            => await Assert.That(ChangeSet.Create(23, [new TextEdit(4, 3, "")]).MapRange(4, 3)).IsEqualTo(new MappedRange(4, 0, MappedRangeKind.Deleted));

        [Test]
        public async Task ARangeThatIsExactlyReplaced()
            => await Assert.That(ChangeSet.Create(23, [new TextEdit(4, 3, "dog")]).MapRange(4, 3)).IsEqualTo(new MappedRange(4, 3, MappedRangeKind.Modified));

        [Test]
        public async Task ARangeInsideAReplacementCoversTheReplacement()
            => await Assert.That(Replacement.MapRange(2, 1)).IsEqualTo(new MappedRange(1, 2, MappedRangeKind.Modified));

        [Test]
        public async Task ARangeOverlappingTheEndOfADeletion()
            => await Assert.That(Deletion.MapRange(3, 2)).IsEqualTo(new MappedRange(1, 1, MappedRangeKind.Modified));

        [Test]
        public async Task ARangeCoveringSeveralEdits()
        {
            var changes = ChangeSet.Create(10, [new TextEdit(1, 1, "AA"), new TextEdit(4, 2, ""), new TextEdit(8, 0, "BBB")]);
            // "abcdefghij" -> "aAAcdghBBBij": "bcdefghi" (1, 8) becomes "AAcdghBBBi" (1, 10)
            await Assert.That(changes.MapRange(1, 8)).IsEqualTo(new MappedRange(1, 10, MappedRangeKind.Modified));
        }

        [Test]
        public async Task EditsTouchingBothEndsOfARange()
        {
            var changes = ChangeSet.Create(10, [new TextEdit(1, 1, "AA"), new TextEdit(4, 2, "")]);
            // "abcdefghij" -> "aAAcdghij": "cd" (2, 2) becomes "cd" (3, 2)
            await Assert.That(changes.MapRange(2, 2)).IsEqualTo(new MappedRange(3, 2, MappedRangeKind.Touched));
        }

        [Test]
        [Arguments(2, Association.Before, 2, MappedRangeKind.Touched)]
        [Arguments(2, Association.After, 4, MappedRangeKind.Touched)]
        [Arguments(3, Association.Before, 5, MappedRangeKind.Unchanged)]
        public async Task EmptyRangesAndAnInsertion(int start, Association association, int expected, MappedRangeKind kind)
            => await Assert.That(Insertion.MapRange(start, 0, association)).IsEqualTo(new MappedRange(expected, 0, kind));

        [Test]
        [Arguments(1, Association.Before, 1, MappedRangeKind.Touched)]
        [Arguments(1, Association.After, 3, MappedRangeKind.Touched)]
        [Arguments(2, Association.Before, 1, MappedRangeKind.Modified)]
        [Arguments(2, Association.After, 3, MappedRangeKind.Modified)]
        [Arguments(4, Association.After, 3, MappedRangeKind.Touched)]
        [Arguments(5, Association.After, 4, MappedRangeKind.Unchanged)]
        public async Task EmptyRangesAndAReplacement(int start, Association association, int expected, MappedRangeKind kind)
            => await Assert.That(Replacement.MapRange(start, 0, association)).IsEqualTo(new MappedRange(expected, 0, kind));

        [Test]
        public async Task EmptyRangeDefaultsToBefore()
            => await Assert.That(Insertion.MapRange(2, 0)).IsEqualTo(new MappedRange(2, 0, MappedRangeKind.Touched));

        [Test]
        public async Task EmptyChangeSetLeavesRangesUnchanged()
            => await Assert.That(ChangeSet.Empty(6).MapRange(2, 3)).IsEqualTo(new MappedRange(2, 3, MappedRangeKind.Unchanged));
    }
}
