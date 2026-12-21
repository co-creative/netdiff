using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class DiffList_CleanupMergeTests
    {
        [Test]
        public async Task CleanupMerge_EmptyDiffList_ReturnsEmptyDiffList()
        {
            // Cleanup a messy diff.
            // Null case.
            var result = new List<Diff>().CleanupMerge().ToList();
            var expected = new List<Diff>();

            await Assert.That(result).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }

        [Test]
        public async Task CleanupMerge_AlreadyCleaned_ReturnsSameList()
        {
            var result = new List<Diff> { Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("c") }.CleanupMerge().ToList();

            var expected = new[] { Diff.Equal("a"), Diff.Delete("b"), Diff.Insert("c") };

            await Assert.That(result).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SubsequentEqualitiesAreMerged()
        {
            var diffs = new List<Diff> { Diff.Equal("a"), Diff.Equal("b"), Diff.Equal("c") }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Equal("abc") }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SubsequentDeletesAreMerged()
        {
            var diffs = new List<Diff> { Diff.Delete("a"), Diff.Delete("b"), Diff.Delete("c") }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Delete("abc") }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SubsequentInsertsAreMerged()
        {
            var diffs = new List<Diff> { Diff.Insert("a"), Diff.Insert("b"), Diff.Insert("c") }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Insert("abc") }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task InterweavedInsertDeletesAreMerged()
        {

            // Merge interweave.
            var diffs = new List<Diff>
            {
                Diff.Delete("a"),
                Diff.Insert("b"),
                Diff.Delete("c"),
                Diff.Insert("d"),
                Diff.Equal("e"),
                Diff.Equal("f")
            }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Delete("ac"), Diff.Insert("bd"), Diff.Equal("ef") }, CollectionOrdering.Matching);
        }


        [Test]
        public async Task PrefixSuffixDetection()
        {

            // Prefix and suffix detection.
            var diffs = new List<Diff> { Diff.Delete("a"), Diff.Insert("abc"), Diff.Delete("dc") }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Equal("a"), Diff.Delete("d"), Diff.Insert("b"), Diff.Equal("c") }, CollectionOrdering.Matching);
        }
        [Test]
        public async Task PrefixSuffixDetectionWithEqualities()
        {

            // Prefix and suffix detection.
            var diffs = new List<Diff>
            {
                Diff.Equal("x"),
                Diff.Delete("a"),
                Diff.Insert("abc"),
                Diff.Delete("dc"),
                Diff.Equal("y")
            }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Equal("xa"), Diff.Delete("d"), Diff.Insert("b"), Diff.Equal("cy") }, CollectionOrdering.Matching);
        }


        [Test]
        public async Task SlideEditLeft()
        {
            // Slide edit left.
            var diffs = new List<Diff> { Diff.Equal("a"), Diff.Insert("ba"), Diff.Equal("c") }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Insert("ab"), Diff.Equal("ac") }, CollectionOrdering.Matching);
        }


        [Test]
        public async Task SlideEditRight()
        {

            // Slide edit right.
            var diffs = new List<Diff> { Diff.Equal("c"), Diff.Insert("ab"), Diff.Equal("a") }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Equal("ca"), Diff.Insert("ba") }, CollectionOrdering.Matching);

        }


        [Test]
        public async Task SlideEditLeftRecursive()
        {
            // Slide edit left recursive.
            var diffs = new List<Diff>
            {
                Diff.Equal("a"),
                Diff.Delete("b"),
                Diff.Equal("c"),
                Diff.Delete("ac"),
                Diff.Equal("x")
            }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Delete("abc"), Diff.Equal("acx") }, CollectionOrdering.Matching);

        }


        [Test]
        public async Task SlideEditRightRecursive()
        {
            // Slide edit right recursive.
            var diffs = new List<Diff>
            {
                Diff.Equal("x"),
                Diff.Delete("ca"),
                Diff.Equal("c"),
                Diff.Delete("b"),
                Diff.Equal("a")
            }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Equal("xca"), Diff.Delete("cba") }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task EmptyMerge()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("b"),
                Diff.Insert("ab"),
                Diff.Equal("c")
            }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Insert("a"), Diff.Equal("bc") }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task EmptyEquality()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal(""),
                Diff.Insert("a"),
                Diff.Equal("b")
            }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff> { Diff.Insert("a"), Diff.Equal("b") }, CollectionOrdering.Matching);

        }

        [Test]
        public async Task FourEditElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("12"),
                Diff.Equal("xyz"),
                Diff.Delete("cd"),
                Diff.Insert("34")
            }.CleanupMerge().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("12"),
                Diff.Equal("xyz"),
                Diff.Delete("cd"),
                Diff.Insert("34")
            }, CollectionOrdering.Matching);
        }

    }

}
