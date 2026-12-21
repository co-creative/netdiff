using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class MergeResultTests
    {
        // base "a\nb\nc\nd\ne\n": ours changes b and d, theirs changes b and d differently.
        static MergeResult TwoConflicts() => Merge.Compute("a\nb\nc\nd\ne\n", "a\nB1\nc\nD1\ne\n", "a\nB2\nc\nD2\ne\n");

        [Test]
        public async Task TryGetTextIsFalseWithConflicts()
        {
            var result = TwoConflicts();

            await Assert.That(result.HasConflicts).IsTrue();
            await Assert.That(result.Conflicts.Length).IsEqualTo(2);
            await Assert.That(result.TryGetText(out var text)).IsFalse();
            await Assert.That(text).IsNull();
        }

        [Test]
        public async Task ResolveCallsTheFunctionForEachConflictInOrder()
        {
            var result = TwoConflicts();
            var seen = new List<string>();

            var text = result.Resolve(c => { seen.Add(c.BaseText); return c.OursText + c.TheirsText; });

            await Assert.That(seen).IsEquivalentTo(["b\n", "d\n"], CollectionOrdering.Matching);
            await Assert.That(text).IsEqualTo("a\nB1\nB2\nc\nD1\nD2\ne\n");
        }

        [Test]
        public async Task ResolveWithoutConflictsGivesTheMergedTextAndDoesNotCallTheFunction()
        {
            var result = Merge.Compute("a\nb\nc\n", "A\nb\nc\n", "a\nb\nC\n");

            await Assert.That(result.Resolve(_ => throw new InvalidOperationException())).IsEqualTo("A\nb\nC\n");
        }

        [Test]
        public void ResolveValidatesItsArgumentAndTheFunctionsResult()
        {
            var result = TwoConflicts();

            Assert.ThrowsExactly<ArgumentNullException>("resolveConflict", () => result.Resolve(null!));
            Assert.ThrowsExactly<InvalidOperationException>(() => result.Resolve(_ => null!));
        }

        [Test]
        public async Task ConflictsAreTheConflictRegions()
        {
            var result = TwoConflicts();

            await Assert.That(result.Conflicts).IsEquivalentTo(result.Regions.Where(r => r.Kind == MergeRegionKind.Conflict), CollectionOrdering.Matching);
        }

        [Test]
        public async Task ValueEquality()
        {
            var a = TwoConflicts();
            var b = TwoConflicts();
            var other = Merge.Compute("a\nb\n", "A\nb\n", "a\nB\n");

            await Assert.That(b).IsEqualTo(a);
            await Assert.That(b.GetHashCode()).IsEqualTo(a.GetHashCode());
            await Assert.That(other).IsNotEqualTo(a);
            await Assert.That(b.Regions[1]).IsEqualTo(a.Regions[1]);
        }
    }
}
