using System;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetMapThroughTests
    {
        [Test]
        public async Task AnEditElsewhereIsShifted()
        {
            // base "a\nb\nc\nd\n"
            var mapping = await Assert.That(ChangeSet.Create(8, [new TextEdit(6, 1, "D")]).MapThrough(ChangeSet.Create(8, [new TextEdit(0, 1, "AA")]))).HasSingleItem();
            await Assert.That(mapping.Outcome).IsEqualTo(EditMappingOutcome.Mapped);
            await Assert.That(mapping.Edit).IsEqualTo(new TextEdit(6, 1, "D"));
            await Assert.That(mapping.MappedEdit).IsEqualTo(new TextEdit(7, 1, "D"));
            await Assert.That(mapping.ConflictingEdits).IsEmpty();
        }

        [Test]
        public async Task TheSameEditOnBothSides()
        {
            var mapping = await Assert.That(ChangeSet.Create(8, [new TextEdit(6, 1, "D")]).MapThrough(ChangeSet.Create(8, [new TextEdit(6, 1, "D")]))).HasSingleItem();
            await Assert.That(mapping.Outcome).IsEqualTo(EditMappingOutcome.AlreadyApplied);
            await Assert.That(mapping.MappedEdit).IsNull();
            await Assert.That(mapping.ConflictingEdits).IsEquivalentTo([new TextEdit(6, 1, "D")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task DifferentEditsOfTheSameRange()
        {
            // base "a\nb\nc\n"
            var mapping = await Assert.That(ChangeSet.Create(6, [new TextEdit(2, 1, "B1")]).MapThrough(ChangeSet.Create(6, [new TextEdit(2, 1, "B2")]))).HasSingleItem();
            await Assert.That(mapping.Outcome).IsEqualTo(EditMappingOutcome.Conflict);
            await Assert.That(mapping.MappedEdit).IsNull();
            await Assert.That(mapping.ConflictingEdits).IsEquivalentTo([new TextEdit(2, 1, "B2")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task TouchingEdits()
        {
            var ours = ChangeSet.Create(6, [new TextEdit(2, 2, "B\n")]);
            var theirs = ChangeSet.Create(6, [new TextEdit(4, 1, "C")]);
            await Assert.That((await Assert.That(ours.MapThrough(theirs)).HasSingleItem()).Outcome).IsEqualTo(EditMappingOutcome.Conflict);
            var mapping = await Assert.That(ours.MapThrough(theirs, new MapThroughOptions { AdjacentEditsConflict = false })).HasSingleItem();
            await Assert.That(mapping.Outcome).IsEqualTo(EditMappingOutcome.Mapped);
            await Assert.That(mapping.MappedEdit).IsEqualTo(new TextEdit(2, 2, "B\n"));
        }

        [Test]
        public async Task TheSameResultFromDifferentEdits()
        {
            const string text = "The Buyer shall pay within 30 days.";
            var ours = ChangeSet.Create(35, [new TextEdit(27, 2, "35")]);
            var theirs = ChangeSet.Create(35, [new TextEdit(28, 1, "5")]);
            await Assert.That((await Assert.That(ours.MapThrough(theirs, new MapThroughOptions { BaseText = text })).HasSingleItem()).Outcome).IsEqualTo(EditMappingOutcome.AlreadyApplied);
            await Assert.That((await Assert.That(ours.MapThrough(theirs)).HasSingleItem()).Outcome).IsEqualTo(EditMappingOutcome.Conflict);
        }

        [Test]
        [Arguments(Association.Before, 2)]
        [Arguments(Association.After, 4)]
        public async Task AnInsertionAtTheBoundaryOfAnotherEdit(Association association, int expectedStart)
        {
            var mapping = await Assert.That(ChangeSet.Create(6, [new TextEdit(2, 0, "X")])
                .MapThrough(ChangeSet.Create(6, [new TextEdit(2, 2, "YY")]), new MapThroughOptions { AdjacentEditsConflict = false, InsertionAssociation = association })).HasSingleItem();
            await Assert.That(mapping.Outcome).IsEqualTo(EditMappingOutcome.Mapped);
            await Assert.That(mapping.MappedEdit).IsEqualTo(new TextEdit(expectedStart, 0, "X"));
        }

        [Test]
        public async Task AnInsertionAtTheBoundaryOfAnotherEditConflictsByDefault()
            => await Assert.That((await Assert.That(ChangeSet.Create(6, [new TextEdit(2, 0, "X")])
                .MapThrough(ChangeSet.Create(6, [new TextEdit(2, 2, "YY")]))).HasSingleItem()).Outcome).IsEqualTo(EditMappingOutcome.Conflict);

        [Test]
        public async Task InsertionsAtTheSameOffsetConflictEvenWhenAdjacentEditsDoNot()
        {
            var options = new MapThroughOptions { AdjacentEditsConflict = false };
            var different = await Assert.That(ChangeSet.Create(6, [new TextEdit(2, 0, "X")]).MapThrough(ChangeSet.Create(6, [new TextEdit(2, 0, "Y")]), options)).HasSingleItem();
            await Assert.That(different.Outcome).IsEqualTo(EditMappingOutcome.Conflict);
            var same = await Assert.That(ChangeSet.Create(6, [new TextEdit(2, 0, "X")]).MapThrough(ChangeSet.Create(6, [new TextEdit(2, 0, "X")]), options)).HasSingleItem();
            await Assert.That(same.Outcome).IsEqualTo(EditMappingOutcome.AlreadyApplied);
        }

        [Test]
        public async Task AnInsertionInsideAnotherEditConflicts()
            => await Assert.That((await Assert.That(ChangeSet.Create(6, [new TextEdit(3, 0, "X")])
                .MapThrough(ChangeSet.Create(6, [new TextEdit(2, 2, "YY")]), new MapThroughOptions { AdjacentEditsConflict = false })).HasSingleItem()).Outcome).IsEqualTo(EditMappingOutcome.Conflict);

        [Test]
        public async Task AChainOfConflictsIsOneGroup()
        {
            // base "abcdefghij"; ours changes "bc" and "ef", theirs changes "cde": one group over "bcdef".
            var ours = ChangeSet.Create(10, [new TextEdit(1, 2, "BC"), new TextEdit(4, 2, "EF"), new TextEdit(8, 1, "I")]);
            var theirs = ChangeSet.Create(10, [new TextEdit(2, 3, "CDE"), new TextEdit(9, 1, "J")]);
            var mappings = ours.MapThrough(theirs, new MapThroughOptions { AdjacentEditsConflict = false });
            await Assert.That(mappings.Length).IsEqualTo(3);
            await Assert.That(mappings[0].Outcome).IsEqualTo(EditMappingOutcome.Conflict);
            await Assert.That(mappings[1].Outcome).IsEqualTo(EditMappingOutcome.Conflict);
            await Assert.That(mappings[0].ConflictingEdits).IsEquivalentTo([new TextEdit(2, 3, "CDE")], CollectionOrdering.Matching);
            await Assert.That(mappings[1].ConflictingEdits).IsEquivalentTo([new TextEdit(2, 3, "CDE")], CollectionOrdering.Matching);
            await Assert.That(mappings[2].Outcome).IsEqualTo(EditMappingOutcome.Mapped);
            await Assert.That(mappings[2].MappedEdit).IsEqualTo(new TextEdit(8, 1, "I"));
        }

        [Test]
        public async Task GroupTextsOfEqualLengthAreComparedPieceByPiece()
        {
            // base "abcdefghij"; ours "XY" for "bc" and "ZZ" for "gh": "XYdefZZ" over "bcdefgh". Theirs replaces it all.
            const string text = "abcdefghij";
            var ours = ChangeSet.Create(10, [new TextEdit(1, 2, "XY"), new TextEdit(6, 2, "ZZ")]);
            var withText = new MapThroughOptions { BaseText = text };
            foreach (var m in ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 7, "XYdefZZ")]), withText))
                await Assert.That(m.Outcome).IsEqualTo(EditMappingOutcome.AlreadyApplied);
            // Same length, one character different inside the base piece "def", at a piece boundary, at either end.
            foreach (var other in new[] { "XYdeFZZ", "XYDefZZ", "XYdefZz", "xYdefZZ" })
            {
                foreach (var m in ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 7, other)]), withText))
                    await Assert.That(m.Outcome).IsEqualTo(EditMappingOutcome.Conflict);
            }
            // Theirs as two edits split elsewhere, giving the same text.
            var split = ChangeSet.Create(10, [new TextEdit(1, 3, "XYd"), new TextEdit(5, 3, "fZZ")]);
            foreach (var m in ours.MapThrough(split, withText))
                await Assert.That(m.Outcome).IsEqualTo(EditMappingOutcome.AlreadyApplied);
        }

        [Test]
        public async Task AGroupThatProducesTheSameTextIsAlreadyApplied()
        {
            // base "abcdefghij"; ours changes "bc" and "ef", theirs "bcdef"; both give "aBCdEFghij".
            const string text = "abcdefghij";
            var ours = ChangeSet.Create(10, [new TextEdit(1, 2, "BC"), new TextEdit(4, 2, "EF")]);
            var withText = new MapThroughOptions { BaseText = text };
            var same = ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 5, "BCdEF")]), withText);
            foreach (var m in same)
            {
                await Assert.That(m.Outcome).IsEqualTo(EditMappingOutcome.AlreadyApplied);
                await Assert.That(m.ConflictingEdits).IsEquivalentTo([new TextEdit(1, 5, "BCdEF")], CollectionOrdering.Matching);
            }
            var withoutText = ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 5, "BCdEF")]));
            foreach (var m in withoutText)
                await Assert.That(m.Outcome).IsEqualTo(EditMappingOutcome.Conflict);
            var different = ours.MapThrough(ChangeSet.Create(10, [new TextEdit(1, 5, "BCDEF")]), withText);
            foreach (var m in different)
                await Assert.That(m.Outcome).IsEqualTo(EditMappingOutcome.Conflict);
        }

        [Test]
        public async Task EmptySets()
        {
            await Assert.That(ChangeSet.Empty(6).MapThrough(ChangeSet.Create(6, [new TextEdit(1, 1, "X")]))).IsEmpty();
            var mapping = await Assert.That(ChangeSet.Create(6, [new TextEdit(1, 1, "X")]).MapThrough(ChangeSet.Empty(6))).HasSingleItem();
            await Assert.That(mapping.MappedEdit).IsEqualTo(new TextEdit(1, 1, "X"));
        }

        [Test]
        public void BaseLengthMismatch()
        {
            var ours = ChangeSet.Create(6, [new TextEdit(1, 1, "X")]);
            Assert.ThrowsExactly<ArgumentException>(() => ours.MapThrough(ChangeSet.Empty(5)));
            Assert.ThrowsExactly<ArgumentException>(() => ours.MapThrough(ChangeSet.Empty(6), new MapThroughOptions { BaseText = "abc" }));
            Assert.ThrowsExactly<ArgumentNullException>(() => ours.MapThrough(null!));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ours.MapThrough(ChangeSet.Empty(6), new MapThroughOptions { InsertionAssociation = (Association)7 }));
        }

        [Test]
        public async Task EditMappingValueEquality()
        {
            var ours = ChangeSet.Create(6, [new TextEdit(2, 1, "B1")]);
            var theirs = ChangeSet.Create(6, [new TextEdit(2, 1, "B2")]);
            await Assert.That(ours.MapThrough(theirs)[0]).IsEqualTo(ours.MapThrough(theirs)[0]);
            await Assert.That(ours.MapThrough(theirs)[0].GetHashCode()).IsEqualTo(ours.MapThrough(theirs)[0].GetHashCode());
            await Assert.That(ours.MapThrough(ChangeSet.Create(6, [new TextEdit(2, 1, "B3")]))[0]).IsNotEqualTo(ours.MapThrough(theirs)[0]);
        }
    }
}
