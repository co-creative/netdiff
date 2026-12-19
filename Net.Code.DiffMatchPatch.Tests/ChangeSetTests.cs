using System;
using System.Linq;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetTests
    {
        [Fact]
        public void OverlappingEditsAreRejected()
            => Assert.Throws<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(1, 3, "X"), new TextEdit(2, 1, "Y")]));

        [Fact]
        public void InsertionInsideAnotherEditIsRejected()
            => Assert.Throws<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(1, 3, "X"), new TextEdit(2, 0, "Y")]));

        [Fact]
        public void TouchingEditsAreCombined()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 1, "Y"), new TextEdit(1, 1, "X")]);
            Assert.Equal<TextEdit>([new TextEdit(1, 2, "XY")], changes.Edits);
            Assert.Equal(6, changes.NewLength);
        }

        [Fact]
        public void AnInsertionAtTheStartOfAnEditIsCombinedWithIt()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 1, "Y"), new TextEdit(2, 0, "X")]);
            Assert.Equal<TextEdit>([new TextEdit(2, 1, "XY")], changes.Edits);
        }

        [Fact]
        public void InsertionsAtTheSameOffsetAreCombinedInTheGivenOrder()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 0, "X"), new TextEdit(2, 0, "Y")]);
            Assert.Equal<TextEdit>([new TextEdit(2, 0, "XY")], changes.Edits);
        }

        [Fact]
        public void EmptyEditsAreDropped()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 0, ""), new TextEdit(4, 1, "Z")]);
            Assert.Equal<TextEdit>([new TextEdit(4, 1, "Z")], changes.Edits);
        }

        [Fact]
        public void AnEditOutsideTheBaseIsRejected()
            => Assert.Throws<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(5, 2, "X")]));

        [Fact]
        public void AnInsertionAtTheEndOfTheBaseIsAccepted()
            => Assert.Equal("abcX", ChangeSet.Create(3, [new TextEdit(3, 0, "X")]).Apply("abc"));

        [Fact]
        public void CreateValidates()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ChangeSet.Create(-1, []));
            Assert.Throws<ArgumentNullException>(() => ChangeSet.Create(6, null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => ChangeSet.Empty(-1));
            Assert.Throws<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(int.MaxValue, 1, "X")]));
        }

        [Fact]
        public void TextEditValidates()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TextEdit(-1, 0, ""));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TextEdit(0, -1, ""));
            Assert.Throws<ArgumentNullException>(() => new TextEdit(0, 0, null!));
            Assert.Equal("", default(TextEdit).NewText);
        }

        [Fact]
        public void EmptyHasNoEdits()
        {
            var changes = ChangeSet.Empty(6);
            Assert.Empty(changes.Edits);
            Assert.Equal(6, changes.BaseLength);
            Assert.Equal(6, changes.NewLength);
            Assert.Equal("abcdef", changes.Apply("abcdef"));
        }

        [Fact]
        public void ValueEquality()
        {
            var a = ChangeSet.Create(6, [new TextEdit(1, 1, "X"), new TextEdit(2, 1, "Y")]);
            var b = ChangeSet.Create(6, [new TextEdit(1, 2, "XY")]);
            Assert.Equal(a, b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.NotEqual(a, ChangeSet.Create(7, [new TextEdit(1, 2, "XY")]));
            Assert.NotEqual(a, ChangeSet.Create(6, [new TextEdit(1, 2, "XZ")]));
            Assert.Equal(ChangeSet.Empty(3), ChangeSet.Create(3, []));
        }

        [Fact]
        public void Apply()
            => Assert.Equal("AbcdeF", ChangeSet.Create(6, [new TextEdit(0, 1, "A"), new TextEdit(5, 1, "F")]).Apply("abcdef"));

        [Fact]
        public void ApplyWithWrongBaseLengthThrows()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(0, 1, "A")]);
            Assert.Throws<ArgumentException>(() => changes.Apply("abc"));
            Assert.Throws<ArgumentNullException>(() => changes.Apply(null!));
        }

        [Fact]
        public void ToChangeSetInsertion()
        {
            var changes = Diff.Compute("The cat sat.", "The cart sat.").ToChangeSet();
            Assert.Equal(12, changes.BaseLength);
            Assert.Equal(13, changes.NewLength);
            Assert.Equal<TextEdit>([new TextEdit(6, 0, "r")], changes.Edits);
        }

        [Fact]
        public void ToChangeSetWordReplacement()
        {
            var changes = Diff.Compute("The cat sat.", "The cart sat.", new DiffOptions { Granularity = DiffGranularity.Word }).ToChangeSet();
            Assert.Equal<TextEdit>([new TextEdit(4, 3, "cart")], changes.Edits);
        }

        [Fact]
        public void ToChangeSetCombinesARunOfDeletionsAndInsertions()
        {
            var diffs = DiffResult.Create([Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("X"), Diff.Delete("c"), Diff.Insert("Y"), Diff.Equal("d")]);
            Assert.Equal<TextEdit>([new TextEdit(1, 2, "XY")], diffs.ToChangeSet().Edits);
        }

        [Fact]
        public void ToChangeSetDropsEditsThatChangeNothing()
        {
            var diffs = DiffResult.Create([Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("b"), Diff.Equal("x"), Diff.Delete("c"), Diff.Equal("d")]);
            Assert.Equal<TextEdit>([new TextEdit(3, 1, "")], diffs.ToChangeSet().Edits);
        }

        [Fact]
        public void ToChangeSetCombinesRunsSeparatedByAnEmptyEquality()
        {
            var diffs = DiffResult.Create([Diff.Delete("a"), Diff.Equal(""), Diff.Insert("X")]);
            var changes = diffs.ToChangeSet();
            Assert.Equal<TextEdit>([new TextEdit(0, 1, "X")], changes.Edits);
            Assert.Equal(1, changes.BaseLength);
        }

        [Fact]
        public void ToChangeSetOfAnEmptyResult()
        {
            Assert.Equal(ChangeSet.Empty(0), default(DiffResult).ToChangeSet());
            Assert.Equal(ChangeSet.Empty(3), Diff.Compute("abc", "abc").ToChangeSet());
        }

        [Theory]
        [InlineData(DiffGranularity.Character)]
        [InlineData(DiffGranularity.Word)]
        [InlineData(DiffGranularity.Line)]
        public void ToChangeSetRoundTrip(DiffGranularity granularity)
        {
            var options = new DiffOptions { Granularity = granularity };
            foreach (var alphabet in new[] { "ab", "abc \n", "ab \r\n\t.,", "a\U0001F600 \n" })
            {
                foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 17, 200, alphabet))
                {
                    var changes = Diff.Compute(a, b, options).ToChangeSet();
                    Assert.Equal(a.Length, changes.BaseLength);
                    Assert.Equal(b.Length, changes.NewLength);
                    Assert.Equal(b, changes.Apply(a));
                    AssertCanonical(changes);
                }
            }
        }

        internal static void AssertCanonical(ChangeSet changes)
        {
            var edits = changes.Edits;
            for (var i = 0; i < edits.Length; i++)
            {
                Assert.InRange(edits[i].End, 0, changes.BaseLength);
                Assert.False(edits[i].Length == 0 && edits[i].NewText.Length == 0, "empty edit");
                if (i > 0)
                    Assert.True(edits[i - 1].End < edits[i].Start, "edits overlap or touch");
            }
            Assert.Equal(changes.BaseLength + edits.Sum(e => e.NewText.Length - e.Length), changes.NewLength);
        }
    }
}
