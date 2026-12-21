using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class DiffListTests
    {
        [Test]
        public async Task CleanupsReturnDiffResult()
        {
            var diffs = new List<Diff> { Diff.Delete("m"), Diff.Insert("s"), Diff.Equal("o"), Diff.Delete("use"), Diff.Insert("fas") };

            DiffResult readable = diffs.MakeHumanReadable();
            DiffResult efficient = diffs.OptimizeForMachineProcessing();

            await Assert.That(readable).IsEqualTo(DiffResult.Create(new[] { Diff.Delete("mouse"), Diff.Insert("sofas") }));
            await Assert.That(readable.Text1()).IsEqualTo("mouse");
            await Assert.That(efficient.Text2()).IsEqualTo("sofas");
        }

        [Test]
        public async Task DiffPrettyHtmlTest()
        {

            // Pretty print.
            var diffs = new List<Diff>
            {
                Diff.Equal("a\n"),
                Diff.Delete("<B>b</B>"),
                Diff.Insert("c&d")
            };
            await Assert.That(diffs.PrettyHtml()).IsEqualTo("<span>a&para;<br></span><del style=\"background:#ffe6e6;\">&lt;B&gt;b&lt;/B&gt;</del><ins style=\"background:#e6ffe6;\">c&amp;d</ins>");
        }

        [Test]
        public async Task PrettyHtmlUnchanged()
        {
            var diffs = new[] { Diff.Equal("a\n"), Diff.Delete("<B>b</B>"), Diff.Insert("c&d") };

            await Assert.That(diffs.PrettyHtml()).IsEqualTo("<span>a&para;<br></span><del style=\"background:#ffe6e6;\">&lt;B&gt;b&lt;/B&gt;</del><ins style=\"background:#e6ffe6;\">c&amp;d</ins>");
        }

        [Test]
        public async Task Text1_ReturnsText1()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal("jump"),
                Diff.Delete("s"),
                Diff.Insert("ed"),
                Diff.Equal(" over "),
                Diff.Delete("the"),
                Diff.Insert("a"),
                Diff.Equal(" lazy")
            };
            await Assert.That(diffs.Text1()).IsEqualTo("jumps over the lazy");
        }

        [Test]
        public async Task Text2_ReturnsText2()
        {
            // Compute the source and destination texts.
            var diffs = new List<Diff>
            {
                Diff.Equal("jump"),
                Diff.Delete("s"),
                Diff.Insert("ed"),
                Diff.Equal(" over "),
                Diff.Delete("the"),
                Diff.Insert("a"),
                Diff.Equal(" lazy")
            };
            await Assert.That(diffs.Text2()).IsEqualTo("jumped over a lazy");
        }

        [Test]
        public async Task FindEquivalentLocation2_LocationInEquality_FindsLocation()
        {

            // Translate a location in text1 to text2.
            var diffs = new List<Diff>
            {
                Diff.Delete("a"),
                Diff.Insert("1234"),
                Diff.Equal("xyz")
            };
            await Assert.That(diffs.FindEquivalentLocation2(2)).IsEqualTo(5);
        }
        [Test]
        public async Task FindEquivalentLocation2_LocationOnDeletion_FindsLocation()
        {

            var diffs = new List<Diff>
            {
                Diff.Equal("a"),
                Diff.Delete("1234"),
                Diff.Equal("xyz")
            };
            await Assert.That(diffs.FindEquivalentLocation2(3)).IsEqualTo(1);
        }

        [Test]
        public async Task Levenshtein_WithTrailingEquality()
        {

            var diffs = new List<Diff>
            {
                Diff.Delete("abc"),
                Diff.Insert("1234"),
                Diff.Equal("xyz")
            };
            await Assert.That(diffs.Levenshtein()).IsEqualTo(4);
        }
        [Test]
        public async Task Levenshtein_WithLeadingEquality()
        {
            var diffs = new List<Diff>
            {
                Diff.Equal("xyz"),
                Diff.Delete("abc"),
                Diff.Insert("1234")
            };
            await Assert.That(diffs.Levenshtein()).IsEqualTo(4);

        }
        [Test]
        public async Task Levenshtein_WithMiddleEquality()
        {
            var diffs = new List<Diff>
            {
                Diff.Delete("abc"),
                Diff.Equal("xyz"),
                Diff.Insert("1234")
            };
            await Assert.That(diffs.Levenshtein()).IsEqualTo(7);
        }
        [Test]
        public async Task DiffBisectTest_NoTimeout()
        {

            // Normal.
            var a = "cat";
            var b = "map";
            // Since the resulting diff hasn't been normalized, it would be ok if
            // the insertion and deletion pairs are swapped.
            // If the order changes, tweak this test as required.
            var diffs = new List<Diff>
            {
                Diff.Delete("c"),
                Diff.Insert("m"),
                Diff.Equal("a"),
                Diff.Delete("t"),
                Diff.Insert("p")
            };
            await Assert.That(DiffAlgorithm.MyersDiffBisect(a, b, DiffEngine.NoDeadline, CancellationToken.None)).IsEquivalentTo(diffs, CollectionOrdering.Matching);
        }


        [Test]
        public async Task DiffBisectTest_WithTimeout()
        {
            var a = "cat";
            var b = "map";

            var diffs = new List<Diff> { Diff.Delete("cat"), Diff.Insert("map") };
            await Assert.That(DiffAlgorithm.MyersDiffBisect(a, b, deadline: 0, CancellationToken.None)).IsEquivalentTo(diffs, CollectionOrdering.Matching);
        }
    }
}
