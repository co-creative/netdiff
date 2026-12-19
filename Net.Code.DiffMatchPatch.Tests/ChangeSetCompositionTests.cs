using System;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetCompositionTests
    {
        [Fact]
        public void EditsInDifferentPlaces()
        {
            var composed = ChangeSet.Create(6, [new TextEdit(0, 1, "A")]).Compose(ChangeSet.Create(6, [new TextEdit(5, 1, "F")]));
            Assert.Equal(ChangeSet.Create(6, [new TextEdit(0, 1, "A"), new TextEdit(5, 1, "F")]), composed);
        }

        [Fact]
        public void AnEditInsideAnEarlierInsertion()
        {
            var composed = ChangeSet.Create(3, [new TextEdit(1, 0, "XYZ")]).Compose(ChangeSet.Create(6, [new TextEdit(2, 1, "")]));
            Assert.Equal<TextEdit>([new TextEdit(1, 0, "XZ")], composed.Edits);
            Assert.Equal(3, composed.BaseLength);
            Assert.Equal(5, composed.NewLength);
        }

        [Fact]
        public void AnEditSpanningAnInsertionAndBaseText()
        {
            // "abcdef" -> "abXYcdef" -> "abXQef"
            var composed = ChangeSet.Create(6, [new TextEdit(2, 0, "XY")]).Compose(ChangeSet.Create(8, [new TextEdit(3, 3, "Q")]));
            Assert.Equal<TextEdit>([new TextEdit(2, 2, "XQ")], composed.Edits);
            Assert.Equal("abXQef", composed.Apply("abcdef"));
        }

        [Fact]
        public void AnEditThatUndoesAnInsertionLeavesNoEdit()
        {
            var composed = ChangeSet.Create(6, [new TextEdit(2, 0, "XY")]).Compose(ChangeSet.Create(8, [new TextEdit(2, 2, "")]));
            Assert.Equal(ChangeSet.Empty(6), composed);
        }

        [Fact]
        public void EditsThatTouchAfterCompositionAreCombined()
        {
            // "abcdef" -> "aef" -> "aZef"
            var composed = ChangeSet.Create(6, [new TextEdit(1, 3, "")]).Compose(ChangeSet.Create(3, [new TextEdit(1, 0, "Z")]));
            Assert.Equal<TextEdit>([new TextEdit(1, 3, "Z")], composed.Edits);
        }

        [Fact]
        public void LengthMismatch()
        {
            var a = ChangeSet.Create(6, [new TextEdit(0, 1, "A")]);
            Assert.Throws<ArgumentException>(() => a.Compose(ChangeSet.Empty(5)));
            Assert.Throws<ArgumentNullException>(() => a.Compose(null!));
        }

        [Fact]
        public void Invert()
        {
            var inverse = ChangeSet.Create(6, [new TextEdit(1, 3, "Q")]).Invert("abcdef");
            Assert.Equal(4, inverse.BaseLength);
            Assert.Equal<TextEdit>([new TextEdit(1, 1, "bcd")], inverse.Edits);
            Assert.Equal("abcdef", inverse.Apply("aQef"));
        }

        [Fact]
        public void InvertValidates()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(1, 3, "Q")]);
            Assert.Throws<ArgumentException>(() => changes.Invert("abc"));
            Assert.Throws<ArgumentNullException>(() => changes.Invert(null!));
        }

        [Fact]
        public void InvertKeepsEditsApart()
        {
            // An insertion and a deletion become a deletion and an insertion.
            var inverse = ChangeSet.Create(6, [new TextEdit(1, 0, "X"), new TextEdit(3, 2, "")]).Invert("abcdef");
            Assert.Equal<TextEdit>([new TextEdit(1, 1, ""), new TextEdit(4, 0, "de")], inverse.Edits);
        }
    }
}
