using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class MergeResultTests
    {
        // base "a\nb\nc\nd\ne\n": ours changes b and d, theirs changes b and d differently.
        static MergeResult TwoConflicts() => Merge.Compute("a\nb\nc\nd\ne\n", "a\nB1\nc\nD1\ne\n", "a\nB2\nc\nD2\ne\n");

        [Fact]
        public void TryGetTextIsFalseWithConflicts()
        {
            var result = TwoConflicts();

            Assert.True(result.HasConflicts);
            Assert.Equal(2, result.Conflicts.Length);
            Assert.False(result.TryGetText(out var text));
            Assert.Null(text);
        }

        [Fact]
        public void ResolveCallsTheFunctionForEachConflictInOrder()
        {
            var result = TwoConflicts();
            var seen = new List<string>();

            var text = result.Resolve(c => { seen.Add(c.BaseText); return c.OursText + c.TheirsText; });

            Assert.Equal(["b\n", "d\n"], seen);
            Assert.Equal("a\nB1\nB2\nc\nD1\nD2\ne\n", text);
        }

        [Fact]
        public void ResolveWithoutConflictsGivesTheMergedTextAndDoesNotCallTheFunction()
        {
            var result = Merge.Compute("a\nb\nc\n", "A\nb\nc\n", "a\nb\nC\n");

            Assert.Equal("A\nb\nC\n", result.Resolve(_ => throw new InvalidOperationException()));
        }

        [Fact]
        public void ResolveValidatesItsArgumentAndTheFunctionsResult()
        {
            var result = TwoConflicts();

            Assert.Throws<ArgumentNullException>("resolveConflict", () => result.Resolve(null!));
            Assert.Throws<InvalidOperationException>(() => result.Resolve(_ => null!));
        }

        [Fact]
        public void ConflictsAreTheConflictRegions()
        {
            var result = TwoConflicts();

            Assert.Equal(result.Regions.Where(r => r.Kind == MergeRegionKind.Conflict), result.Conflicts);
        }

        [Fact]
        public void ValueEquality()
        {
            var a = TwoConflicts();
            var b = TwoConflicts();
            var other = Merge.Compute("a\nb\n", "A\nb\n", "a\nB\n");

            Assert.Equal(a, b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.NotEqual(a, other);
            Assert.Equal(a.Regions[1], b.Regions[1]);
        }
    }
}
