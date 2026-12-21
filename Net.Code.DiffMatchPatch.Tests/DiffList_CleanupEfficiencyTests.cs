using System.Collections.Generic;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class DiffList_CleanupEfficiencyTests
    {
        [Test]
        public async Task EmptyList()
        {
            var diffs = new List<Diff>();
            diffs.CleanupEfficiency();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>(), CollectionOrdering.Matching);
        }

        [Test]
        public async Task NoElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("12"),
                Diff.Equal("wxyz"),
                Diff.Delete("cd"),
                Diff.Insert("34")
            };
            diffs.CleanupEfficiency();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("12"),
                Diff.Equal("wxyz"),
                Diff.Delete("cd"),
                Diff.Insert("34")
            }, CollectionOrdering.Matching);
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
            }.CleanupEfficiency();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abxyzcd"),
                Diff.Insert("12xyz34")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task ThreeEditElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Insert("12"),
                Diff.Equal("x"),
                Diff.Delete("cd"),
                Diff.Insert("34")
            }.CleanupEfficiency();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("xcd"),
                Diff.Insert("12x34")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task BackpassElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("12"),
                Diff.Equal("xy"),
                Diff.Insert("34"),
                Diff.Equal("z"),
                Diff.Delete("cd"),
                Diff.Insert("56")
            }.CleanupEfficiency();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abxyzcd"),
                Diff.Insert("12xy34z56")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task HighCostElimination()
        {
            short highDiffEditCost = 5;

            var diffs = new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("12"),
                Diff.Equal("wxyz"),
                Diff.Delete("cd"),
                Diff.Insert("34")
            }.CleanupEfficiency(highDiffEditCost);
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abwxyzcd"),
                Diff.Insert("12wxyz34")
            }, CollectionOrdering.Matching);
        }
    }
}
