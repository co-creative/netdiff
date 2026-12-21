using System;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetCompositionTests
    {
        [Test]
        public async Task EditsInDifferentPlaces()
        {
            var composed = ChangeSet.Create(6, [new TextEdit(0, 1, "A")]).Compose(ChangeSet.Create(6, [new TextEdit(5, 1, "F")]));
            await Assert.That(composed).IsEqualTo(ChangeSet.Create(6, [new TextEdit(0, 1, "A"), new TextEdit(5, 1, "F")]));
        }

        [Test]
        public async Task AnEditInsideAnEarlierInsertion()
        {
            var composed = ChangeSet.Create(3, [new TextEdit(1, 0, "XYZ")]).Compose(ChangeSet.Create(6, [new TextEdit(2, 1, "")]));
            await Assert.That(composed.Edits).IsEquivalentTo([new TextEdit(1, 0, "XZ")], CollectionOrdering.Matching);
            await Assert.That(composed.BaseLength).IsEqualTo(3);
            await Assert.That(composed.NewLength).IsEqualTo(5);
        }

        [Test]
        public async Task AnEditSpanningAnInsertionAndBaseText()
        {
            // "abcdef" -> "abXYcdef" -> "abXQef"
            var composed = ChangeSet.Create(6, [new TextEdit(2, 0, "XY")]).Compose(ChangeSet.Create(8, [new TextEdit(3, 3, "Q")]));
            await Assert.That(composed.Edits).IsEquivalentTo([new TextEdit(2, 2, "XQ")], CollectionOrdering.Matching);
            await Assert.That(composed.Apply("abcdef")).IsEqualTo("abXQef");
        }

        [Test]
        public async Task AnEditThatUndoesAnInsertionLeavesNoEdit()
        {
            var composed = ChangeSet.Create(6, [new TextEdit(2, 0, "XY")]).Compose(ChangeSet.Create(8, [new TextEdit(2, 2, "")]));
            await Assert.That(composed).IsEqualTo(ChangeSet.Empty(6));
        }

        [Test]
        public async Task EditsThatTouchAfterCompositionAreCombined()
        {
            // "abcdef" -> "aef" -> "aZef"
            var composed = ChangeSet.Create(6, [new TextEdit(1, 3, "")]).Compose(ChangeSet.Create(3, [new TextEdit(1, 0, "Z")]));
            await Assert.That(composed.Edits).IsEquivalentTo([new TextEdit(1, 3, "Z")], CollectionOrdering.Matching);
        }

        [Test]
        public void LengthMismatch()
        {
            var a = ChangeSet.Create(6, [new TextEdit(0, 1, "A")]);
            Assert.ThrowsExactly<ArgumentException>(() => a.Compose(ChangeSet.Empty(5)));
            Assert.ThrowsExactly<ArgumentNullException>(() => a.Compose(null!));
        }

        [Test]
        public async Task Invert()
        {
            var inverse = ChangeSet.Create(6, [new TextEdit(1, 3, "Q")]).Invert("abcdef");
            await Assert.That(inverse.BaseLength).IsEqualTo(4);
            await Assert.That(inverse.Edits).IsEquivalentTo([new TextEdit(1, 1, "bcd")], CollectionOrdering.Matching);
            await Assert.That(inverse.Apply("aQef")).IsEqualTo("abcdef");
        }

        [Test]
        public void InvertValidates()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(1, 3, "Q")]);
            Assert.ThrowsExactly<ArgumentException>(() => changes.Invert("abc"));
            Assert.ThrowsExactly<ArgumentNullException>(() => changes.Invert(null!));
        }

        [Test]
        public async Task InvertKeepsEditsApart()
        {
            // An insertion and a deletion become a deletion and an insertion.
            var inverse = ChangeSet.Create(6, [new TextEdit(1, 0, "X"), new TextEdit(3, 2, "")]).Invert("abcdef");
            await Assert.That(inverse.Edits).IsEquivalentTo([new TextEdit(1, 1, ""), new TextEdit(4, 0, "de")], CollectionOrdering.Matching);
        }
    }
}
