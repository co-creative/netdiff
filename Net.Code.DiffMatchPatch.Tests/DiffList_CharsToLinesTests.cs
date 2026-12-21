using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{

    public class DiffList_CharsToLinesTests
    {
        [Test]
        public async Task CharsToLines_ValidCharsWithCorrespondingLines_RestoresDiffsCorrectly()
        {
            // Convert chars up to lines.
            var diffs = new List<Diff>
            {
                Diff.Equal("\u0001\u0002\u0001"),
                Diff.Insert("\u0002\u0001\u0002")
            };
            var tmpVector = new List<string> { "", "alpha\n", "beta\n" };
            var expected = new List<Diff>
            {
                Diff.Equal("alpha\nbeta\nalpha\n"),
                Diff.Insert("beta\nalpha\nbeta\n")
            };
            var result = diffs.CharsToLines(tmpVector).ToList();
            await Assert.That(result).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }

        [Test]
        public async Task CharsToLines_MoreThan256Chars_RestoresDiffCorrectly()
        {

            // More than 256 to reveal any 8-bit limitations.
            var n = 300;
            var tmpVector = new List<string>();
            var lineList = new StringBuilder();
            var charList = new StringBuilder();
            for (var x = 1; x < n + 1; x++)
            {
                tmpVector.Add(x + "\n");
                lineList.Append(x + "\n");
                charList.Append(Convert.ToChar(x));
            }
            await Assert.That(tmpVector.Count).IsEqualTo(n);
            var lines = lineList.ToString();
            var chars = charList.ToString();
            await Assert.That(chars.Length).IsEqualTo(n);
            tmpVector.Insert(0, "");
            var diffs = new[]
            {
                Diff.Delete(chars)
            };

            var result = diffs.CharsToLines(tmpVector).ToList();

            var expected = new List<Diff>
            {
                Diff.Delete(lines)
            };
            await Assert.That(result).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }
    }
}
