using System.Collections.Generic;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class DiffList_CleanupSemanticTests
    {
        [Test]
        public async Task EmptyList()
        {
            var diffs = new List<Diff>().CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>(), CollectionOrdering.Matching);
        }

        [Test]
        public async Task NoEliminiation1()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("cd"),
                Diff.Equal("12"),
                Diff.Delete("e")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Insert("cd"),
                Diff.Equal("12"),
                Diff.Delete("e")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task NoElimination2()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("abc"),
                Diff.Insert("ABC"),
                Diff.Equal("1234"),
                Diff.Delete("wxyz")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abc"),
                Diff.Insert("ABC"),
                Diff.Equal("1234"),
                Diff.Delete("wxyz")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SimpleElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("a"),
                Diff.Equal("b"),
                Diff.Delete("c")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abc"),
                Diff.Insert("b")
            }, CollectionOrdering.Matching);
        }



        [Test]
        public async Task BackpassElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("ab"),
                Diff.Equal("cd"),
                Diff.Delete("e"),
                Diff.Equal("f"),
                Diff.Insert("g")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abcdef"),
                Diff.Insert("cdfg")
            }, CollectionOrdering.Matching);

        }

        [Test]
        public async Task MultipleEliminations()
        {
            var diffs = new List<Diff>
            {
                Diff.Insert("1"),
                Diff.Equal("A"),
                Diff.Delete("B"),
                Diff.Insert("2"),
                Diff.Equal("_"),
                Diff.Insert("1"),
                Diff.Equal("A"),
                Diff.Delete("B"),
                Diff.Insert("2")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("AB_AB"),
                Diff.Insert("1A2_1A2")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task WordBoundaries()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal("The c"),
                Diff.Delete("ow and the c"),
                Diff.Equal("at.")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Equal("The "),
                Diff.Delete("cow and the "),
                Diff.Equal("cat.")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task NoOverlapElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("abcxx"),
                Diff.Insert("xxdef")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abcxx"),
                Diff.Insert("xxdef")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task OverlapElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("abcxxx"),
                Diff.Insert("xxxdef")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abc"),
                Diff.Equal("xxx"),
                Diff.Insert("def")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task ReverseOverlapElimination()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("xxxabc"),
                Diff.Insert("defxxx")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Insert("def"),
                Diff.Equal("xxx"),
                Diff.Delete("abc")
            }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task TwoOverlapEliminations()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("abcd1212"),
                Diff.Insert("1212efghi"),
                Diff.Equal("----"),
                Diff.Delete("A3"),
                Diff.Insert("3BC")
            }.CleanupSemantic();
            await Assert.That(diffs).IsEquivalentTo(new List<Diff>
            {
                Diff.Delete("abcd"),
                Diff.Equal("1212"),
                Diff.Insert("efghi"),
                Diff.Equal("----"),
                Diff.Delete("A"),
                Diff.Equal("3"),
                Diff.Insert("BC")
            }, CollectionOrdering.Matching);
        }


    }
}
