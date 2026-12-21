using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class DiffList_CleanupSemanticLosslessTests
    {
        [Test]
        public async Task EmptyList_WhenCleaned_RemainsEmptyList()
        {
            // Slide Diffs to match logical boundaries.
            // Null case.
            var diffs = new List<Diff>().CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>(), CollectionOrdering.Matching);
        }

        [Test]
        public async Task SingleDiff_WhenCleaned_Remains()
        {
            // Blank lines.
            var diffs = new List<Diff>
            {
                Diff.Equal("AAA"),
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("AAA"),
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task TwoDiffs_WhenCleaned_Remains()
        {
            // Blank lines.
            var diffs = new List<Diff>
            {
                Diff.Equal("AAA"),
                Diff.Insert("BBB"),
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("AAA"),
                Diff.Insert("BBB"),
            }, CollectionOrdering.Matching);
        }
        [Test]
        public async Task ThreeDiffs_WhenCleaned_Remains()
        {
            // Blank lines.
            var diffs = new List<Diff>
            {
                Diff.Equal("AAA"),
                Diff.Insert("BBB"),
                Diff.Delete("CCC"),
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("AAA"),
                Diff.Insert("BBB"),
                Diff.Delete("CCC"),
            }, CollectionOrdering.Matching);
        }
        [Test]
        public async Task FourDiffs_WhenCleaned_Remains()
        {
            // Blank lines.
            var diffs = new List<Diff>
            {
                Diff.Equal("AAA"),
                Diff.Insert("BBB"),
                Diff.Delete("CCC"),
                Diff.Equal("DDD"),
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("AAA"),
                Diff.Insert("BBB"),
                Diff.Delete("CCC"),
                Diff.Equal("DDD"),
            }, CollectionOrdering.Matching);
        }


        [Test]
        public async Task BlankLines()
        {
            // Blank lines.
            var diffs = new List<Diff>
            {
                Diff.Equal("AAA\r\n\r\nBBB"),
                Diff.Insert("\r\nDDD\r\n\r\nBBB"),
                Diff.Equal("\r\nEEE")
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("AAA\r\n\r\n"),
                Diff.Insert("BBB\r\nDDD\r\n\r\n"),
                Diff.Equal("BBB\r\nEEE")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task NoCleanup()
        {
            // Line boundaries.
            var diffs = new List<Diff>
            {
                Diff.Equal("AAA\r\n"),
                Diff.Insert("BBB DDD\r\n"),
                Diff.Equal("BBB EEE\r\n"),
                Diff.Insert("FFF GGG\r\n"),
                Diff.Equal("HHH III"),
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("AAA\r\n"),
                Diff.Insert("BBB DDD\r\n"),
                Diff.Equal("BBB EEE\r\n"),
                Diff.Insert("FFF GGG\r\n"),
                Diff.Equal("HHH III"),
            }, CollectionOrdering.Matching);

        }

        [Test]
        public async Task LineBoundaries()
        {

            // Line boundaries.
            var diffs = new List<Diff>
            {
                Diff.Equal("AAA\r\nBBB"),
                Diff.Insert(" DDD\r\nBBB"),
                Diff.Equal(" EEE")
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("AAA\r\n"),
                Diff.Insert("BBB DDD\r\n"),
                Diff.Equal("BBB EEE")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task WordBoundaries()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal("The c"),
                Diff.Insert("ow and the c"),
                Diff.Equal("at.")
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("The "),
                Diff.Insert("cow and the "),
                Diff.Equal("cat.")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task AlphaNumericBoundaries()
        {
            // Alphanumeric boundaries.
            var diffs = new List<Diff>
            {
                Diff.Equal("The-c"),
                Diff.Insert("ow-and-the-c"),
                Diff.Equal("at.")
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("The-"),
                Diff.Insert("cow-and-the-"),
                Diff.Equal("cat.")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task HittingTheStart()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal("a"),
                Diff.Delete("a"),
                Diff.Equal("ax")
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("a"),
                Diff.Equal("aax")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task HittingTheEnd()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal("xa"),
                Diff.Delete("a"),
                Diff.Equal("a")
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("xaa"),
                Diff.Delete("a")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SentenceBoundaries()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal("The xxx. The "),
                Diff.Insert("zzz. The "),
                Diff.Equal("yyy.")
            }.CleanupSemanticLossless().ToList();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("The xxx."),
                Diff.Insert(" The zzz."),
                Diff.Equal(" The yyy.")
            }, CollectionOrdering.Matching);
        }


    }
}
