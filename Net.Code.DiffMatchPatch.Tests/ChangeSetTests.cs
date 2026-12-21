using System;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class ChangeSetTests
    {
        [Test]
        public void OverlappingEditsAreRejected()
            => Assert.ThrowsExactly<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(1, 3, "X"), new TextEdit(2, 1, "Y")]));

        [Test]
        public void InsertionInsideAnotherEditIsRejected()
            => Assert.ThrowsExactly<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(1, 3, "X"), new TextEdit(2, 0, "Y")]));

        [Test]
        public async Task TouchingEditsAreCombined()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 1, "Y"), new TextEdit(1, 1, "X")]);
            await Assert.That(changes.Edits).IsEquivalentTo([new TextEdit(1, 2, "XY")], CollectionOrdering.Matching);
            await Assert.That(changes.NewLength).IsEqualTo(6);
        }

        [Test]
        public async Task AnInsertionAtTheStartOfAnEditIsCombinedWithIt()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 1, "Y"), new TextEdit(2, 0, "X")]);
            await Assert.That(changes.Edits).IsEquivalentTo([new TextEdit(2, 1, "XY")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task InsertionsAtTheSameOffsetAreCombinedInTheGivenOrder()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 0, "X"), new TextEdit(2, 0, "Y")]);
            await Assert.That(changes.Edits).IsEquivalentTo([new TextEdit(2, 0, "XY")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task EmptyEditsAreDropped()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(2, 0, ""), new TextEdit(4, 1, "Z")]);
            await Assert.That(changes.Edits).IsEquivalentTo([new TextEdit(4, 1, "Z")], CollectionOrdering.Matching);
        }

        [Test]
        public void AnEditOutsideTheBaseIsRejected()
            => Assert.ThrowsExactly<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(5, 2, "X")]));

        [Test]
        public async Task AnInsertionAtTheEndOfTheBaseIsAccepted()
            => await Assert.That(ChangeSet.Create(3, [new TextEdit(3, 0, "X")]).Apply("abc")).IsEqualTo("abcX");

        [Test]
        public void CreateValidates()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ChangeSet.Create(-1, []));
            Assert.ThrowsExactly<ArgumentNullException>(() => ChangeSet.Create(6, null!));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ChangeSet.Empty(-1));
            Assert.ThrowsExactly<ArgumentException>(() => ChangeSet.Create(6, [new TextEdit(int.MaxValue, 1, "X")]));
        }

        [Test]
        public async Task TextEditValidates()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TextEdit(-1, 0, ""));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TextEdit(0, -1, ""));
            Assert.ThrowsExactly<ArgumentNullException>(() => new TextEdit(0, 0, null!));
            await Assert.That(default(TextEdit).NewText).IsEqualTo("");
        }

        [Test]
        public async Task EmptyHasNoEdits()
        {
            var changes = ChangeSet.Empty(6);
            await Assert.That(changes.Edits).IsEmpty();
            await Assert.That(changes.BaseLength).IsEqualTo(6);
            await Assert.That(changes.NewLength).IsEqualTo(6);
            await Assert.That(changes.Apply("abcdef")).IsEqualTo("abcdef");
        }

        [Test]
        public async Task ValueEquality()
        {
            var a = ChangeSet.Create(6, [new TextEdit(1, 1, "X"), new TextEdit(2, 1, "Y")]);
            var b = ChangeSet.Create(6, [new TextEdit(1, 2, "XY")]);
            await Assert.That(b).IsEqualTo(a);
            await Assert.That(b.GetHashCode()).IsEqualTo(a.GetHashCode());
            await Assert.That(ChangeSet.Create(7, [new TextEdit(1, 2, "XY")])).IsNotEqualTo(a);
            await Assert.That(ChangeSet.Create(6, [new TextEdit(1, 2, "XZ")])).IsNotEqualTo(a);
            await Assert.That(ChangeSet.Create(3, [])).IsEqualTo(ChangeSet.Empty(3));
        }

        [Test]
        public async Task Apply()
            => await Assert.That(ChangeSet.Create(6, [new TextEdit(0, 1, "A"), new TextEdit(5, 1, "F")]).Apply("abcdef")).IsEqualTo("AbcdeF");

        [Test]
        public void ApplyWithWrongBaseLengthThrows()
        {
            var changes = ChangeSet.Create(6, [new TextEdit(0, 1, "A")]);
            Assert.ThrowsExactly<ArgumentException>(() => changes.Apply("abc"));
            Assert.ThrowsExactly<ArgumentNullException>(() => changes.Apply(null!));
        }

        [Test]
        public async Task ToChangeSetInsertion()
        {
            var changes = Diff.Compute("The cat sat.", "The cart sat.").ToChangeSet();
            await Assert.That(changes.BaseLength).IsEqualTo(12);
            await Assert.That(changes.NewLength).IsEqualTo(13);
            await Assert.That(changes.Edits).IsEquivalentTo([new TextEdit(6, 0, "r")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task ToChangeSetWordReplacement()
        {
            var changes = Diff.Compute("The cat sat.", "The cart sat.", new DiffOptions { Granularity = DiffGranularity.Word }).ToChangeSet();
            await Assert.That(changes.Edits).IsEquivalentTo([new TextEdit(4, 3, "cart")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task ToChangeSetCombinesARunOfDeletionsAndInsertions()
        {
            var diffs = DiffResult.Create([Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("X"), Diff.Delete("c"), Diff.Insert("Y"), Diff.Equal("d")]);
            await Assert.That(diffs.ToChangeSet().Edits).IsEquivalentTo([new TextEdit(1, 2, "XY")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task ToChangeSetDropsEditsThatChangeNothing()
        {
            var diffs = DiffResult.Create([Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("b"), Diff.Equal("x"), Diff.Delete("c"), Diff.Equal("d")]);
            await Assert.That(diffs.ToChangeSet().Edits).IsEquivalentTo([new TextEdit(3, 1, "")], CollectionOrdering.Matching);
        }

        [Test]
        public async Task ToChangeSetCombinesRunsSeparatedByAnEmptyEquality()
        {
            var diffs = DiffResult.Create([Diff.Delete("a"), Diff.Equal(""), Diff.Insert("X")]);
            var changes = diffs.ToChangeSet();
            await Assert.That(changes.Edits).IsEquivalentTo([new TextEdit(0, 1, "X")], CollectionOrdering.Matching);
            await Assert.That(changes.BaseLength).IsEqualTo(1);
        }

        [Test]
        public async Task ToChangeSetOfAnEmptyResult()
        {
            await Assert.That(default(DiffResult).ToChangeSet()).IsEqualTo(ChangeSet.Empty(0));
            await Assert.That(Diff.Compute("abc", "abc").ToChangeSet()).IsEqualTo(ChangeSet.Empty(3));
        }

        [Test]
        [Arguments(DiffGranularity.Character)]
        [Arguments(DiffGranularity.Word)]
        [Arguments(DiffGranularity.Line)]
        public async Task ToChangeSetRoundTrip(DiffGranularity granularity)
        {
            var options = new DiffOptions { Granularity = granularity };
            foreach (var alphabet in new[] { "ab", "abc \n", "ab \r\n\t.,", "a\U0001F600 \n" })
            {
                foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 17, 200, alphabet))
                {
                    var changes = Diff.Compute(a, b, options).ToChangeSet();
                    await Assert.That(changes.BaseLength).IsEqualTo(a.Length);
                    await Assert.That(changes.NewLength).IsEqualTo(b.Length);
                    await Assert.That(changes.Apply(a)).IsEqualTo(b);
                    await AssertCanonical(changes);
                }
            }
        }

        internal static async Task AssertCanonical(ChangeSet changes)
        {
            var edits = changes.Edits;
            for (var i = 0; i < edits.Length; i++)
            {
                await Assert.That(edits[i].End).IsBetween(0, changes.BaseLength).Inclusive();
                await Assert.That(edits[i].Length == 0 && edits[i].NewText.Length == 0).IsFalse().Because("empty edit");
                if (i > 0)
                    await Assert.That(edits[i - 1].End < edits[i].Start).IsTrue().Because("edits overlap or touch");
            }
            await Assert.That(changes.NewLength).IsEqualTo(changes.BaseLength + edits.Sum(e => e.NewText.Length - e.Length));
        }
    }
}
