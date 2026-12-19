using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;
using static Net.Code.DiffMatchPatch.Diff;

namespace Net.Code.DiffMatchPatch.Tests
{
    [Collection(TimingCollection.Name)]
    public class Diff_ComputeTests
    {
        [Fact]
        public void DiffBetweenTwoEmptyStrings_IsEmpty()
        {
            var diffs = new List<Diff>();
            Assert.Equal(diffs, Diff.Compute("", ""));
        }
        [Fact]
        public void DiffBetweenTwoEqualStrings_IsOneEquality()
        {
            var expected1 = new List<Diff> { Equal("abc") };
            Assert.Equal(expected1, Diff.Compute("abc", "abc"));
        }
        [Fact]
        public void SimpleInsert()
        {
            var expected2 = new List<Diff> { Equal("ab"), Insert("123"), Equal("c") };
            Assert.Equal(expected2, Diff.Compute("abc", "ab123c"));
        }

        [Fact]
        public void SimpleDelete()
        {
            var expected3 = new List<Diff> { Equal("a"), Delete("123"), Equal("bc") };
            Assert.Equal(expected3, Diff.Compute("a123bc", "abc"));
        }

        [Fact]
        public void TwoInsertions()
        {
            var expected4 = new List<Diff>
            {
                Equal("a"),
                Insert("123"),
                Equal("b"),
                Insert("456"),
                Equal("c")
            };
            Assert.Equal(expected4, Diff.Compute("abc", "a123b456c"));

        }

        [Fact]
        public void TwoDeletes()
        {
            var expected5 = new List<Diff>
            {
                Equal("a"),
                Delete("123"),
                Equal("b"),
                Delete("456"),
                Equal("c")
            };
            Assert.Equal(expected5, Diff.Compute("a123b456c", "abc", new DiffOptions { LineSpeedup = false, Timeout = TimeSpan.FromSeconds(1) }));
        }

        [Fact]
        public void SimpleDeleteInsert_NoTimeout()
        {
            // Perform a real diff.
            // Switch off the timeout.
            var expected6 = new List<Diff> { Delete("a"), Insert("b") };
            Assert.Equal(expected6, Diff.Compute("a", "b", new DiffOptions { LineSpeedup = false }));
        }

        [Fact]
        public void SentenceChange1()
        {
            var expected7 = new List<Diff>
            {
                Delete("Apple"),
                Insert("Banana"),
                Equal("s are a"),
                Insert("lso"),
                Equal(" fruit.")
            };
            Assert.Equal(expected7, Diff.Compute("Apples are a fruit.", "Bananas are also fruit.", new DiffOptions { LineSpeedup = false }));
        }


        [Fact]
        public void SpecialCharacters_NoTimeout()
        {
            var expected8 = new List<Diff>
            {
                Delete("a"),
                Insert("\u0680"),
                Equal("x"),
                Delete("\t"),
                Insert(new string(new char[] {(char) 0}))
            };
            Assert.Equal(expected8, Diff.Compute("ax\t", "\u0680x" + (char)0, new DiffOptions { LineSpeedup = false }));
        }


        [Fact]
        public void DiffWithOverlap1()
        {
            var expected9 = new List<Diff>
            {
                Delete("1"),
                Equal("a"),
                Delete("y"),
                Equal("b"),
                Delete("2"),
                Insert("xab")
            };
            Assert.Equal(expected9, Diff.Compute("1ayb2", "abxab", new DiffOptions { LineSpeedup = false }));
        }


        [Fact]
        public void DiffWithOverlap2()
        {
            var expected10 = new List<Diff> { Insert("xaxcx"), Equal("abc"), Delete("y") };
            Assert.Equal(expected10, Diff.Compute("abcy", "xaxcxabc", new DiffOptions { LineSpeedup = false }));
        }

        [Fact]
        public void DiffWithOverlap3()
        {
            var expected11 = new List<Diff>
            {
                Delete("ABCD"),
                Equal("a"),
                Delete("="),
                Insert("-"),
                Equal("bcd"),
                Delete("="),
                Insert("-"),
                Equal("efghijklmnopqrs"),
                Delete("EFGHIJKLMNOefg")
            };
            Assert.Equal(expected11,
                Diff.Compute("ABCDa=bcd=efghijklmnopqrsEFGHIJKLMNOefg", "a-bcd-efghijklmnopqrs", new DiffOptions { LineSpeedup = false }));
        }
        [Fact]
        public void LargeEquality()
        {
            var expected12 = new List<Diff>
            {
                Insert(" "),
                Equal("a"),
                Insert("nd"),
                Equal(" [[Pennsylvania]]"),
                Delete(" and [[New")
            };
            Assert.Equal(expected12,
                Diff.Compute("a [[Pennsylvania]] and [[New", " and [[Pennsylvania]]", new DiffOptions { LineSpeedup = false }));
        }

        [Fact]
        public void Compute_WithHalfMatch()
        {
            var a = "Lorem ipsum dolor sit amet, consectetuer adipiscing elit, \r\nsed diam nonummy nibh euismod tincidunt ut laoreet dolore magna \r\naliquam erat volutpat. Ut wisi enim ad minim veniam, quis nostrud exerci \r\ntation ullamcorper suscipit lobortis nisl ut aliquip ex ea commodo consequat. \r\nDuis autem vel eum iriure dolor in hendrerit in vulputate velit esse molestie \r\nconsequat, vel illum dolore eu feugiat nulla facilisis at vero eros et accumsan\r\net iusto odio dignissim qui blandit praesent luptatum zzril delenit augue duis dolore \r\nte feugait nulla facilisi. Nam liber tempor cum soluta nobis eleifend option congue nihil \r\nimperdiet doming id quod mazim placerat facer possim assum. Typi non habent claritatem insitam; \r\nest usus legentis in iis qui facit eorum claritatem. Investigationes demonstraverunt lectores \r\nlegere me lius quod ii legunt saepius. Claritas est etiam processus dynamicus, qui sequitur\r\nmutationem consuetudium lectorum. Mirum est notare quam littera gothica, quam nunc putamus \r\nparum claram, anteposuerit litterarum formas humanitatis per seacula quarta decima et quinta \r\ndecima. Eodem modo typi, qui nunc nobis videntur parum clari, fiant sollemnes in futurum.";
            var b = "Lorem ipsum dolor sit amet, adipiscing elit, \r\nsed diam nonummy nibh euismod tincidunt ut laoreet dolore vobiscum magna \r\naliquam erat volutpat. Ut wisi enim ad minim veniam, quis nostrud exerci \r\ntation ullamcorper suscipit lobortis nisl ut aliquip ex ea commodo consequat. \r\nDuis autem vel eum iriure dolor in hendrerit in vulputate velit esse molestie \r\nconsequat, vel illum dolore eu feugiat nulla facilisis at vero eros et accumsan\r\net iusto odio dignissim qui blandit praesent luptatum zzril delenit augue duis dolore \r\nte feugait nulla facilisi. Nam liber tempor cum soluta nobis eleifend option congue nihil \r\nimperdiet doming id quod mazim placerat facer possim assum. Typi non habent claritatem insitam; \r\nest usus legentis in iis qui facit eorum claritatem. Investigationes demonstraverunt lectores \r\nlegere me lius quod ii legunt saepius. Claritas est etiam processus dynamicus, qui sequitur\r\nmutationem consuetudium lectorum. Mirum est notare quam littera gothica, putamus \r\nparum claram, anteposuerit litterarum formas humanitatis per seacula quarta decima et quinta \r\ndecima. Eodem modo typi, qui nunc nobis videntur parum clari, fiant sollemnes in futurum.";
            var collection = Diff.Compute(a, b, new DiffOptions { Timeout = TimeSpan.FromSeconds(5) });
            var p = Patch.FromDiffs(collection);
            var result = p.Apply(a);
            Assert.Equal(b, result.Item1);
        }

        [Theory]
        [MemberData(nameof(DifferentialTests.Alphabets), MemberType = typeof(DifferentialTests))]
        public void DefaultOptionsMatchOriginal(string alphabet, int maxLength)
        {
            var original = new Original.diff_match_patch { Diff_Timeout = 0 };
            foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 37 + maxLength, maxLength, alphabet))
            {
                // Without the line speed-up, the default options give the original's diff exactly.
                var characterDiff = Diff.Compute(a, b, new DiffOptions { LineSpeedup = false });
                Assert.Equal(
                    original.diff_main(a, b, false).Select(d => (d.operation.ToString().ToUpperInvariant(), d.text)),
                    characterDiff.Select(d => (d.Operation.ToString().ToUpperInvariant(), d.Text)));

                // With it (the default), the result is valid; see DefaultOptionsWithLineSpeedupMatch1_0.
                var lineSpeedupDiff = Diff.Compute(a, b);
                Assert.Equal(a, lineSpeedupDiff.Text1());
                Assert.Equal(b, lineSpeedupDiff.Text2());
            }
        }

        /// <summary>
        /// With the line speed-up, Diff.Compute does not always give the original's diff_main result: on this corpus,
        /// 178 of 1200 results differ from the original's, most only in how the original splits or leaves empty
        /// equalities, a few in where an edit sits. The hash pins the results to those of Diff.Compute 1.0.0
        /// (computed with Diff.Compute(a, b, 0f, true) at commit a6d0cc7), so that the 2.0 changes keep them.
        /// </summary>
        [Fact]
        public void DefaultOptionsWithLineSpeedupMatch1_0()
        {
            var text = new StringBuilder();
            foreach (var row in DifferentialTests.Alphabets)
            {
                var (alphabet, maxLength) = ((string)row[0], (int)row[1]);
                foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 37 + maxLength, maxLength, alphabet))
                {
                    foreach (var d in Diff.Compute(a, b))
                        text.Append((char)d.Operation).Append(d.Text.Length).Append(':').Append(d.Text);
                    text.Append('\u0001');
                }
            }
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
            Assert.Equal("46F03FD946038C363205E67AA3CD7CC3700159B066583B7C04E3E3974F1AD0ED", hash);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void ZeroOrNegativeTimeoutThrows(int milliseconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                Diff.Compute("a", "b", new DiffOptions { Timeout = TimeSpan.FromMilliseconds(milliseconds) }));
        }

        [Fact]
        public void CancelledTokenThrows()
        {
            Assert.ThrowsAny<OperationCanceledException>(() => Diff.Compute("a", "b", null, new CancellationToken(true)));
            Assert.ThrowsAny<OperationCanceledException>(() =>
                Diff.Compute("The quick brown fox.", "The slow brown dog.", new DiffOptions { Timeout = TimeSpan.FromSeconds(10) }, new CancellationToken(true)));
        }

        [Fact]
        public void CancellationDuringDiffThrows()
        {
            var (a, b) = LargeUnrelatedTexts();
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            Assert.ThrowsAny<OperationCanceledException>(() => Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }, cts.Token));
        }

        [Fact]
        public void TimeoutGivesValidDiff()
        {
            var (a, b) = LargeUnrelatedTexts();
            var timeout = TimeSpan.FromMilliseconds(100);

            var stopWatch = Stopwatch.StartNew();
            var diffs = Diff.Compute(a, b, new DiffOptions { LineSpeedup = false, Timeout = timeout });
            var elapsed = stopWatch.Elapsed;

            Assert.Equal(a, diffs.Text1());
            Assert.Equal(b, diffs.Text2());
            // The diff stops after the timeout. The upper bound is generous because shared CI runners can be slow;
            // without the timeout, this diff takes far longer.
            Assert.True(timeout <= elapsed.Add(TimeSpan.FromMilliseconds(1)), $"Expected timeout < elapsed. Elapsed = {elapsed}, Timeout = {timeout}.");
            Assert.True(TimeSpan.FromTicks(10 * timeout.Ticks) > elapsed, $"Expected elapsed < 10 * timeout. Elapsed = {elapsed}, Timeout = {timeout}.");
        }

        [Theory]
        [InlineData("mouse", "sofas")]
        [InlineData("The quick brown fox jumps over the lazy dog.", "That quick brown fox jumped over a lazy dog.")]
        [InlineData("abcxxx", "xxxdef")]
        public void CleanupOptionsMatchCleanupMethods(string a, string b)
        {
            var diffs = Diff.Compute(a, b);
            Assert.Equal(diffs, Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.None }));
            Assert.Equal(diffs.MakeHumanReadable(), Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.Semantic }));
            Assert.Equal(diffs.OptimizeForMachineProcessing(), Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.Efficiency }));
            Assert.Equal(diffs.OptimizeForMachineProcessing(diffEditCost: 6), Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.Efficiency, EditCost = 6 }));
        }

        [Theory]
        [InlineData(DiffGranularity.Word)]
        [InlineData(DiffGranularity.Line)]
        public void WordAndLineGranularityAreNotSupportedYet(DiffGranularity granularity)
        {
            Assert.Throws<NotSupportedException>(() => Diff.Compute("a", "b", new DiffOptions { Granularity = granularity }));
        }

        private static (string, string) LargeUnrelatedTexts()
        {
            var a =
                "`Twas brillig, and the slithy toves\nDid gyre and gimble in the wabe:\nAll mimsy were the borogoves,\nAnd the mome raths outgrabe.\n";
            var b =
                "I am the very model of a modern major general,\nI've information vegetable, animal, and mineral,\nI know the kings of England, and I quote the fights historical,\nFrom Marathon to Waterloo, in order categorical.\n";
            // Increase the text lengths by 1024 times to ensure a timeout.
            for (var x = 0; x < 10; x++)
            {
                a = a + a;
                b = b + b;
            }
            return (a, b);
        }

        [Fact]
        public void SimpleLinemodeSpeedup()
        {
            // Test the linemode speedup.
            // Must be long to pass the 100 char cutoff.
            var a =
                "1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n";
            var b =
                "abcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\n";
            Assert.Equal(
                Diff.Compute(a, b),
                Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }));
        }

        [Fact]
        public void SingleLineModeSpeedup()
        {
            var a = "1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890";
            var b = "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij";
            Assert.Equal(Diff.Compute(a, b), Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }));
        }

        [Fact]
        public void OverlapLineMode()
        {
            var a = "1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n";
            var b = "abcdefghij\n1234567890\n1234567890\n1234567890\nabcdefghij\n1234567890\n1234567890\n1234567890\nabcdefghij\n1234567890\n1234567890\n1234567890\nabcdefghij\n";
            var textsLinemode = RebuildTexts(Diff.Compute(a, b));
            var textsTextmode = RebuildTexts(Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }));
            Assert.Equal(textsTextmode, textsLinemode);
        }

        private static Tuple<string, string> RebuildTexts(IEnumerable<Diff> diffs)
        {
            var text = Tuple.Create(new StringBuilder(), new StringBuilder());
            foreach (var myDiff in diffs)
            {
                if (myDiff.Operation != Operation.Insert)
                {
                    text.Item1.Append(myDiff.Text);
                }
                if (myDiff.Operation != Operation.Delete)
                {
                    text.Item2.Append(myDiff.Text);
                }
            }
            return Tuple.Create(text.Item1.ToString(), text.Item2.ToString());
        }
    }
}
