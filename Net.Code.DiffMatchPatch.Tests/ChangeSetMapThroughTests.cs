using System;
using System.Linq;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetMapThroughTests
    {
        [Fact]
        public void AnEditElsewhereIsShifted()
        {
            // base "a\nb\nc\nd\n"
            var mapping = Assert.Single(ChangeSet.Create(8, [new TextEdit(6, 1, "D")]).MapThrough(ChangeSet.Create(8, [new TextEdit(0, 1, "AA")])));
            Assert.Equal(EditMappingOutcome.Mapped, mapping.Outcome);
            Assert.Equal(new TextEdit(6, 1, "D"), mapping.Edit);
            Assert.Equal(new TextEdit(7, 1, "D"), mapping.MappedEdit);
            Assert.Empty(mapping.ConflictingEdits);
        }

        [Fact]
        public void TheSameEditOnBothSides()
        {
            var mapping = Assert.Single(ChangeSet.Create(8, [new TextEdit(6, 1, "D")]).MapThrough(ChangeSet.Create(8, [new TextEdit(6, 1, "D")])));
            Assert.Equal(EditMappingOutcome.AlreadyApplied, mapping.Outcome);
            Assert.Null(mapping.MappedEdit);
            Assert.Equal<TextEdit>([new TextEdit(6, 1, "D")], mapping.ConflictingEdits);
        }

        [Fact]
        public void DifferentEditsOfTheSameRange()
        {
            // base "a\nb\nc\n"
            var mapping = Assert.Single(ChangeSet.Create(6, [new TextEdit(2, 1, "B1")]).MapThrough(ChangeSet.Create(6, [new TextEdit(2, 1, "B2")])));
            Assert.Equal(EditMappingOutcome.Conflict, mapping.Outcome);
            Assert.Null(mapping.MappedEdit);
            Assert.Equal<TextEdit>([new TextEdit(2, 1, "B2")], mapping.ConflictingEdits);
        }

        [Fact]
        public void TouchingEdits()
        {
            var ours = ChangeSet.Create(6, [new TextEdit(2, 2, "B\n")]);
            var theirs = ChangeSet.Create(6, [new TextEdit(4, 1, "C")]);
            Assert.Equal(EditMappingOutcome.Conflict, Assert.Single(ours.MapThrough(theirs)).Outcome);
            var mapping = Assert.Single(ours.MapThrough(theirs, new MapThroughOptions { AdjacentEditsConflict = false }));
            Assert.Equal(EditMappingOutcome.Mapped, mapping.Outcome);
            Assert.Equal(new TextEdit(2, 2, "B\n"), mapping.MappedEdit);
        }

        [Fact]
        public void TheSameResultFromDifferentEdits()
        {
            const string text = "The Buyer shall pay within 30 days.";
            var ours = ChangeSet.Create(35, [new TextEdit(27, 2, "35")]);
            var theirs = ChangeSet.Create(35, [new TextEdit(28, 1, "5")]);
            Assert.Equal(EditMappingOutcome.AlreadyApplied, Assert.Single(ours.MapThrough(theirs, new MapThroughOptions { BaseText = text })).Outcome);
            Assert.Equal(EditMappingOutcome.Conflict, Assert.Single(ours.MapThrough(theirs)).Outcome);
        }

        [Theory]
        [InlineData(Association.Before, 2)]
        [InlineData(Association.After, 4)]
        public void AnInsertionAtTheBoundaryOfAnotherEdit(Association association, int expectedStart)
        {
            var mapping = Assert.Single(ChangeSet.Create(6, [new TextEdit(2, 0, "X")])
                .MapThrough(ChangeSet.Create(6, [new TextEdit(2, 2, "YY")]), new MapThroughOptions { AdjacentEditsConflict = false, InsertionAssociation = association }));
            Assert.Equal(EditMappingOutcome.Mapped, mapping.Outcome);
            Assert.Equal(new TextEdit(expectedStart, 0, "X"), mapping.MappedEdit);
        }

        [Fact]
        public void AnInsertionAtTheBoundaryOfAnotherEditConflictsByDefault()
            => Assert.Equal(EditMappingOutcome.Conflict, Assert.Single(ChangeSet.Create(6, [new TextEdit(2, 0, "X")])
                .MapThrough(ChangeSet.Create(6, [new TextEdit(2, 2, "YY")]))).Outcome);

        [Fact]
        public void InsertionsAtTheSameOffsetConflictEvenWhenAdjacentEditsDoNot()
        {
            var options = new MapThroughOptions { AdjacentEditsConflict = false };
            var different = Assert.Single(ChangeSet.Create(6, [new TextEdit(2, 0, "X")]).MapThrough(ChangeSet.Create(6, [new TextEdit(2, 0, "Y")]), options));
            Assert.Equal(EditMappingOutcome.Conflict, different.Outcome);
            var same = Assert.Single(ChangeSet.Create(6, [new TextEdit(2, 0, "X")]).MapThrough(ChangeSet.Create(6, [new TextEdit(2, 0, "X")]), options));
            Assert.Equal(EditMappingOutcome.AlreadyApplied, same.Outcome);
        }

        [Fact]
        public void AnInsertionInsideAnotherEditConflicts()
            => Assert.Equal(EditMappingOutcome.Conflict, Assert.Single(ChangeSet.Create(6, [new TextEdit(3, 0, "X")])
                .MapThrough(ChangeSet.Create(6, [new TextEdit(2, 2, "YY")]), new MapThroughOptions { AdjacentEditsConflict = false })).Outcome);

        [Fact]
        public void AChainOfConflictsIsOneGroup()
        {
            // base "abcdefghij"; ours changes "bc" and "ef", theirs changes "cde": one group over "bcdef".
            var ours = ChangeSet.Create(10, [new TextEdit(1, 2, "BC"), new TextEdit(4, 2, "EF"), new TextEdit(8, 1, "I")]);
            var theirs = ChangeSet.Create(10, [new TextEdit(2, 3, "CDE"), new TextEdit(9, 1, "J")]);
            var mappings = ours.MapThrough(theirs, new MapThroughOptions { AdjacentEditsConflict = false });
            Assert.Equal(3, mappings.Length);
            Assert.Equal(EditMappingOutcome.Conflict, mappings[0].Outcome);
            Assert.Equal(EditMappingOutcome.Conflict, mappings[1].Outcome);
            Assert.Equal<TextEdit>([new TextEdit(2, 3, "CDE")], mappings[0].ConflictingEdits);
            Assert.Equal<TextEdit>([new TextEdit(2, 3, "CDE")], mappings[1].ConflictingEdits);
            Assert.Equal(EditMappingOutcome.Mapped, mappings[2].Outcome);
            Assert.Equal(new TextEdit(8, 1, "I"), mappings[2].MappedEdit);
        }

        [Fact]
        public void GroupTextsOfEqualLengthAreComparedPieceByPiece()
        {
            // base "abcdefghij"; ours "XY" for "bc" and "ZZ" for "gh": "XYdefZZ" over "bcdefgh". Theirs replaces it all.
            const string text = "abcdefghij";
            var ours = ChangeSet.Create(10, [new TextEdit(1, 2, "XY"), new TextEdit(6, 2, "ZZ")]);
            var withText = new MapThroughOptions { BaseText = text };
            Assert.All(ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 7, "XYdefZZ")]), withText), m => Assert.Equal(EditMappingOutcome.AlreadyApplied, m.Outcome));
            // Same length, one character different inside the base piece "def", at a piece boundary, at either end.
            foreach (var other in new[] { "XYdeFZZ", "XYDefZZ", "XYdefZz", "xYdefZZ" })
                Assert.All(ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 7, other)]), withText), m => Assert.Equal(EditMappingOutcome.Conflict, m.Outcome));
            // Theirs as two edits split elsewhere, giving the same text.
            var split = ChangeSet.Create(10, [new TextEdit(1, 3, "XYd"), new TextEdit(5, 3, "fZZ")]);
            Assert.All(ours.MapThrough(split, withText), m => Assert.Equal(EditMappingOutcome.AlreadyApplied, m.Outcome));
        }

        [Fact]
        public void AGroupThatProducesTheSameTextIsAlreadyApplied()
        {
            // base "abcdefghij"; ours changes "bc" and "ef", theirs "bcdef"; both give "aBCdEFghij".
            const string text = "abcdefghij";
            var ours = ChangeSet.Create(10, [new TextEdit(1, 2, "BC"), new TextEdit(4, 2, "EF")]);
            var withText = new MapThroughOptions { BaseText = text };
            var same = ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 5, "BCdEF")]), withText);
            Assert.All(same, m => Assert.Equal(EditMappingOutcome.AlreadyApplied, m.Outcome));
            Assert.All(same, m => Assert.Equal<TextEdit>([new TextEdit(1, 5, "BCdEF")], m.ConflictingEdits));
            var withoutText = ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 5, "BCdEF")]));
            Assert.All(withoutText, m => Assert.Equal(EditMappingOutcome.Conflict, m.Outcome));
            var different = ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 5, "BCDEF")]), withText);
            Assert.All(different, m => Assert.Equal(EditMappingOutcome.Conflict, m.Outcome));
        }

        [Fact]
        public void EmptySets()
        {
            Assert.Empty(ChangeSet.Empty(6).MapThrough(ChangeSet.Create(6, [new TextEdit(1, 1, "X")])));
            var mapping = Assert.Single(ChangeSet.Create(6, [new TextEdit(1, 1, "X")]).MapThrough(ChangeSet.Empty(6)));
            Assert.Equal(new TextEdit(1, 1, "X"), mapping.MappedEdit);
        }

        [Fact]
        public void BaseLengthMismatch()
        {
            var ours = ChangeSet.Create(6, [new TextEdit(1, 1, "X")]);
            Assert.Throws<ArgumentException>(() => ours.MapThrough(ChangeSet.Empty(5)));
            Assert.Throws<ArgumentException>(() => ours.MapThrough(ChangeSet.Empty(6), new MapThroughOptions { BaseText = "abc" }));
            Assert.Throws<ArgumentNullException>(() => ours.MapThrough(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => ours.MapThrough(ChangeSet.Empty(6), new MapThroughOptions { InsertionAssociation = (Association)7 }));
        }

        [Fact]
        public void EditMappingValueEquality()
        {
            var ours = ChangeSet.Create(6, [new TextEdit(2, 1, "B1")]);
            var theirs = ChangeSet.Create(6, [new TextEdit(2, 1, "B2")]);
            Assert.Equal(ours.MapThrough(theirs)[0], ours.MapThrough(theirs)[0]);
            Assert.Equal(ours.MapThrough(theirs)[0].GetHashCode(), ours.MapThrough(theirs)[0].GetHashCode());
            Assert.NotEqual(ours.MapThrough(theirs)[0], ours.MapThrough(ChangeSet.Create(6, [new TextEdit(2, 1, "B3")]))[0]);
        }
    }
}
