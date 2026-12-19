using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Net.Code.DiffMatchPatch.Diff;
using Orig = Net.Code.DiffMatchPatch.Original;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class Diff_GranularityTests
    {
        private static readonly DiffOptions Words = new() { Granularity = DiffGranularity.Word };
        private static readonly DiffOptions Lines = new() { Granularity = DiffGranularity.Line };

        public static TheoryData<string, string, DiffGranularity, Diff[]> Scenarios => new()
        {
            // Character granularity is the default.
            { "The cat sat.", "The cart sat.", DiffGranularity.Character, new[] { Equal("The ca"), Insert("r"), Equal("t sat.") } },
            // Word granularity replaces whole words.
            { "The cat sat.", "The cart sat.", DiffGranularity.Word, new[] { Equal("The "), Delete("cat"), Insert("cart"), Equal(" sat.") } },
            // Line granularity replaces whole lines.
            { "alpha\nbeta\ngamma\n", "alpha\nbeta2\ngamma\n", DiffGranularity.Line, new[] { Equal("alpha\n"), Delete("beta\n"), Insert("beta2\n"), Equal("gamma\n") } },
            // Round trip with a surrogate pair.
            { "I \U0001F600 it", "I \U0001F622 it", DiffGranularity.Word, new[] { Equal("I "), Delete("\U0001F600"), Insert("\U0001F622"), Equal(" it") } },
            // Last line without a line feed.
            { "a\nb", "a\nc", DiffGranularity.Line, new[] { Equal("a\n"), Delete("b"), Insert("c") } },
            // A changed line ending is a changed line.
            { "a\r\nb\n", "a\nb\n", DiffGranularity.Line, new[] { Delete("a\r\n"), Insert("a\n"), Equal("b\n") } },
            // Punctuation is a token of its own.
            { "Hello, world!", "Hello world!", DiffGranularity.Word, new[] { Equal("Hello"), Delete(","), Equal(" world!") } },
            // Accented letters and combining marks stay inside the word.
            { "cafe\u0301 cre\u0300me", "cafe\u0301 noire", DiffGranularity.Word, new[] { Equal("cafe\u0301 "), Delete("cre\u0300me"), Insert("noire") } },
            // Ideographs are tokens one by one.
            { "我爱猫", "我爱狗", DiffGranularity.Word, new[] { Equal("我爱"), Delete("猫"), Insert("狗") } },
            // Line breaks separate words.
            { "one\ntwo", "one\nthree", DiffGranularity.Word, new[] { Equal("one\n"), Delete("two"), Insert("three") } },
            // Empty and equal texts.
            { "", "", DiffGranularity.Word, Array.Empty<Diff>() },
            { "", "a b", DiffGranularity.Word, new[] { Insert("a b") } },
            { "a\nb\n", "", DiffGranularity.Line, new[] { Delete("a\nb\n") } },
            { "same text", "same text", DiffGranularity.Word, new[] { Equal("same text") } },
        };

        [Theory]
        [MemberData(nameof(Scenarios))]
        public void ComputeGivesTheExpectedDiffs(string text1, string text2, DiffGranularity granularity, Diff[] expected)
        {
            var result = Diff.Compute(text1, text2, new DiffOptions { Granularity = granularity });
            Assert.Equal(expected, result.ToArray());
            Assert.Equal(text1, result.Text1());
            Assert.Equal(text2, result.Text2());
        }

        [Fact]
        public void RoundTripWithWhitespaceAndLineBreaks()
        {
            var result = Diff.Compute("a  b\r\nc", "a b\r\nc d", Words);
            Assert.Equal("a  b\r\nc", result.Text1());
            Assert.Equal("a b\r\nc d", result.Text2());
            AssertOnTokenBoundaries("a  b\r\nc", "a b\r\nc d", DiffGranularity.Word, result);
        }

        [Fact]
        public void LoneSurrogatesRoundTrip()
        {
            var result = Diff.Compute("a\uD800 b\uDC00", "a\uDC00 b\uD800", Words);
            Assert.Equal("a\uD800 b\uDC00", result.Text1());
            Assert.Equal("a\uDC00 b\uD800", result.Text2());
            AssertOnTokenBoundaries("a\uD800 b\uDC00", "a\uDC00 b\uD800", DiffGranularity.Word, result);
        }

        public static TheoryData<string, int, DiffGranularity> Corpus
        {
            get
            {
                var data = new TheoryData<string, int, DiffGranularity>();
                var alphabets = DifferentialTests.Alphabets.Select(row => ((string)row[0], (int)row[1]))
                    .Append(("ab c,\u00E9e\u0301\r\n我\U0001F600", 300));
                foreach (var (alphabet, maxLength) in alphabets)
                    foreach (var granularity in new[] { DiffGranularity.Word, DiffGranularity.Line })
                        data.Add(alphabet, maxLength, granularity);
                return data;
            }
        }

        [Theory]
        [MemberData(nameof(Corpus))]
        public void EveryBoundaryIsATokenBoundary(string alphabet, int maxLength, DiffGranularity granularity)
        {
            foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 41 + maxLength, maxLength, alphabet))
            {
                var result = Diff.Compute(a, b, new DiffOptions { Granularity = granularity });
                Assert.Equal(a, result.Text1());
                Assert.Equal(b, result.Text2());
                AssertOnTokenBoundaries(a, b, granularity, result);
            }
        }

        [Theory]
        [MemberData(nameof(Corpus))]
        public void LineSpeedupIsIgnored(string alphabet, int maxLength, DiffGranularity granularity)
        {
            foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 43 + maxLength, maxLength, alphabet))
            {
                var with = Diff.Compute(a, b, new DiffOptions { Granularity = granularity, LineSpeedup = true });
                var without = Diff.Compute(a, b, new DiffOptions { Granularity = granularity, LineSpeedup = false });
                Assert.Equal(with, without);
            }
        }

        [Theory]
        [InlineData("The quick brown fox", "The slow brown dog")]
        [InlineData("one two three four", "uno dos three cuatro")]
        [InlineData("a\nb\nc\nd\n", "x\nb\ny\nd\n")]
        public void CleanupKeepsTokenBoundariesInExamples(string text1, string text2)
        {
            foreach (var granularity in new[] { DiffGranularity.Word, DiffGranularity.Line })
                foreach (var cleanup in new[] { DiffCleanup.Semantic, DiffCleanup.Efficiency })
                {
                    var result = Diff.Compute(text1, text2, new DiffOptions { Granularity = granularity, Cleanup = cleanup });
                    Assert.Equal(text1, result.Text1());
                    Assert.Equal(text2, result.Text2());
                    AssertOnTokenBoundaries(text1, text2, granularity, result);
                }
        }

        [Fact]
        public void SemanticCleanupEliminatesWordEqualities()
        {
            var result = Diff.Compute("one two three four", "uno dos three cuatro", Words with { Cleanup = DiffCleanup.Semantic });
            Assert.Equal(new[] { Delete("one two"), Insert("uno dos"), Equal(" three "), Delete("four"), Insert("cuatro") }, result.ToArray());
        }

        [Fact]
        public void EditCostCountsTokens()
        {
            // " same " is 3 word tokens, fewer than the edit cost of 4, but 6 characters.
            var result = Diff.Compute("x1 same x2", "y1 same y2", Words with { Cleanup = DiffCleanup.Efficiency, EditCost = 4 });
            Assert.Equal(new[] { Delete("x1 same x2"), Insert("y1 same y2") }, result.ToArray());
        }

        [Theory]
        [MemberData(nameof(Corpus))]
        public void CleanupKeepsTokenBoundaries(string alphabet, int maxLength, DiffGranularity granularity)
        {
            foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 53 + maxLength, maxLength, alphabet))
                foreach (var cleanup in new[] { DiffCleanup.Semantic, DiffCleanup.Efficiency })
                {
                    var result = Diff.Compute(a, b, new DiffOptions { Granularity = granularity, Cleanup = cleanup });
                    Assert.Equal(a, result.Text1());
                    Assert.Equal(b, result.Text2());
                    AssertOnTokenBoundaries(a, b, granularity, result);
                }
        }

        [Fact]
        public void TokenOverflowStaysValid()
        {
            // 70,000 distinct words: more than the 43,690 tokens text1 can encode, so its tail is one token.
            var text1 = string.Join(" ", Enumerable.Range(0, 70000).Select(i => "w" + i));
            var text2 = text1.Replace("w5 ", "x5 ");
            Assert.Equal(text1.Length, text2.Length);

            var result = Diff.Compute(text1, text2, Words);

            Assert.Equal(text1, result.Text1());
            Assert.Equal(text2, result.Text2());
            Assert.Equal(new[] { Equal("w0 w1 w2 w3 w4 "), Delete("w5"), Insert("x5") }, result.Take(3).ToArray());
        }

        private sealed class OriginalLineMode : Orig.diff_match_patch
        {
            public List<Orig.Diff> LineDiff(string text1, string text2)
            {
                var a = diff_linesToChars(text1, text2);
                var diffs = diff_main((string)a[0], (string)a[1], false);
                diff_charsToLines(diffs, (List<string>)a[2]);
                return diffs;
            }
        }

        [Theory]
        [MemberData(nameof(DifferentialTests.Alphabets), MemberType = typeof(DifferentialTests))]
        public void LineGranularityMatchesTheOriginalLineMode(string alphabet, int maxLength)
        {
            var original = new OriginalLineMode { Diff_Timeout = 0 };
            foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 47 + maxLength, maxLength, alphabet))
            {
                var expected = original.LineDiff(a, b).Select(d => (d.operation.ToString().ToUpperInvariant(), d.text));
                var actual = Diff.Compute(a, b, Lines).Select(d => (d.Operation.ToString().ToUpperInvariant(), d.Text));
                Assert.Equal(expected, actual);
            }
        }

        /// <summary>
        /// Asserts that every diff starts and ends on a token boundary of the text(s) it comes from.
        /// </summary>
        internal static void AssertOnTokenBoundaries(string text1, string text2, DiffGranularity granularity, IEnumerable<Diff> diffs)
        {
            var boundaries1 = Boundaries(text1, granularity);
            var boundaries2 = Boundaries(text2, granularity);
            int p1 = 0, p2 = 0;
            foreach (var d in diffs)
            {
                if (d.Operation != Operation.Insert)
                {
                    Assert.Contains(p1, boundaries1);
                    p1 += d.TextLength;
                    Assert.Contains(p1, boundaries1);
                }
                if (d.Operation != Operation.Delete)
                {
                    Assert.Contains(p2, boundaries2);
                    p2 += d.TextLength;
                    Assert.Contains(p2, boundaries2);
                }
            }
        }

        private static HashSet<int> Boundaries(string text, DiffGranularity granularity)
        {
            var boundaries = new HashSet<int> { 0 };
            for (var position = 0; position < text.Length;)
            {
                position = Tokenizer.TokenEnd(granularity, text, position, text.Length);
                boundaries.Add(position);
            }
            return boundaries;
        }
    }
}
