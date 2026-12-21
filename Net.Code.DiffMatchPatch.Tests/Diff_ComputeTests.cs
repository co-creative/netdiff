using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static Net.Code.DiffMatchPatch.Diff;

namespace Net.Code.DiffMatchPatch.Tests
{
    // Measures elapsed time: runs on its own, so that other tests do not compete for the CPU.
    [NotInParallel]
    public class Diff_ComputeTests
    {
        [Test]
        public async Task DiffBetweenTwoEmptyStrings_IsEmpty()
        {
            var diffs = new List<Diff>();
            await Assert.That(Diff.Compute("", "")).IsEquivalentTo(diffs, CollectionOrdering.Matching);
        }
        [Test]
        public async Task DiffBetweenTwoEqualStrings_IsOneEquality()
        {
            var expected1 = new List<Diff> { Equal("abc") };
            await Assert.That(Diff.Compute("abc", "abc")).IsEquivalentTo(expected1, CollectionOrdering.Matching);
        }
        [Test]
        public async Task SimpleInsert()
        {
            var expected2 = new List<Diff> { Equal("ab"), Insert("123"), Equal("c") };
            await Assert.That(Diff.Compute("abc", "ab123c")).IsEquivalentTo(expected2, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SimpleDelete()
        {
            var expected3 = new List<Diff> { Equal("a"), Delete("123"), Equal("bc") };
            await Assert.That(Diff.Compute("a123bc", "abc")).IsEquivalentTo(expected3, CollectionOrdering.Matching);
        }

        [Test]
        public async Task TwoInsertions()
        {
            var expected4 = new List<Diff>
            {
                Equal("a"),
                Insert("123"),
                Equal("b"),
                Insert("456"),
                Equal("c")
            };
            await Assert.That(Diff.Compute("abc", "a123b456c")).IsEquivalentTo(expected4, CollectionOrdering.Matching);

        }

        [Test]
        public async Task TwoDeletes()
        {
            var expected5 = new List<Diff>
            {
                Equal("a"),
                Delete("123"),
                Equal("b"),
                Delete("456"),
                Equal("c")
            };
            await Assert.That(Diff.Compute("a123b456c", "abc", new DiffOptions { LineSpeedup = false, Timeout = TimeSpan.FromSeconds(1) })).IsEquivalentTo(expected5, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SimpleDeleteInsert_NoTimeout()
        {
            // Perform a real diff.
            // Switch off the timeout.
            var expected6 = new List<Diff> { Delete("a"), Insert("b") };
            await Assert.That(Diff.Compute("a", "b", new DiffOptions { LineSpeedup = false })).IsEquivalentTo(expected6, CollectionOrdering.Matching);
        }

        [Test]
        public async Task SentenceChange1()
        {
            var expected7 = new List<Diff>
            {
                Delete("Apple"),
                Insert("Banana"),
                Equal("s are a"),
                Insert("lso"),
                Equal(" fruit.")
            };
            await Assert.That(Diff.Compute("Apples are a fruit.", "Bananas are also fruit.", new DiffOptions { LineSpeedup = false })).IsEquivalentTo(expected7, CollectionOrdering.Matching);
        }


        [Test]
        public async Task SpecialCharacters_NoTimeout()
        {
            var expected8 = new List<Diff>
            {
                Delete("a"),
                Insert("\u0680"),
                Equal("x"),
                Delete("\t"),
                Insert(new string(new char[] {(char) 0}))
            };
            await Assert.That(Diff.Compute("ax\t", "\u0680x" + (char)0, new DiffOptions { LineSpeedup = false })).IsEquivalentTo(expected8, CollectionOrdering.Matching);
        }


        [Test]
        public async Task DiffWithOverlap1()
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
            await Assert.That(Diff.Compute("1ayb2", "abxab", new DiffOptions { LineSpeedup = false })).IsEquivalentTo(expected9, CollectionOrdering.Matching);
        }


        [Test]
        public async Task DiffWithOverlap2()
        {
            var expected10 = new List<Diff> { Insert("xaxcx"), Equal("abc"), Delete("y") };
            await Assert.That(Diff.Compute("abcy", "xaxcxabc", new DiffOptions { LineSpeedup = false })).IsEquivalentTo(expected10, CollectionOrdering.Matching);
        }

        [Test]
        public async Task DiffWithOverlap3()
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
            await Assert.That(Diff.Compute("ABCDa=bcd=efghijklmnopqrsEFGHIJKLMNOefg", "a-bcd-efghijklmnopqrs", new DiffOptions { LineSpeedup = false })).IsEquivalentTo(expected11, CollectionOrdering.Matching);
        }
        [Test]
        public async Task LargeEquality()
        {
            var expected12 = new List<Diff>
            {
                Insert(" "),
                Equal("a"),
                Insert("nd"),
                Equal(" [[Pennsylvania]]"),
                Delete(" and [[New")
            };
            await Assert.That(Diff.Compute("a [[Pennsylvania]] and [[New", " and [[Pennsylvania]]", new DiffOptions { LineSpeedup = false })).IsEquivalentTo(expected12, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Compute_WithHalfMatch()
        {
            var a = "Lorem ipsum dolor sit amet, consectetuer adipiscing elit, \r\nsed diam nonummy nibh euismod tincidunt ut laoreet dolore magna \r\naliquam erat volutpat. Ut wisi enim ad minim veniam, quis nostrud exerci \r\ntation ullamcorper suscipit lobortis nisl ut aliquip ex ea commodo consequat. \r\nDuis autem vel eum iriure dolor in hendrerit in vulputate velit esse molestie \r\nconsequat, vel illum dolore eu feugiat nulla facilisis at vero eros et accumsan\r\net iusto odio dignissim qui blandit praesent luptatum zzril delenit augue duis dolore \r\nte feugait nulla facilisi. Nam liber tempor cum soluta nobis eleifend option congue nihil \r\nimperdiet doming id quod mazim placerat facer possim assum. Typi non habent claritatem insitam; \r\nest usus legentis in iis qui facit eorum claritatem. Investigationes demonstraverunt lectores \r\nlegere me lius quod ii legunt saepius. Claritas est etiam processus dynamicus, qui sequitur\r\nmutationem consuetudium lectorum. Mirum est notare quam littera gothica, quam nunc putamus \r\nparum claram, anteposuerit litterarum formas humanitatis per seacula quarta decima et quinta \r\ndecima. Eodem modo typi, qui nunc nobis videntur parum clari, fiant sollemnes in futurum.";
            var b = "Lorem ipsum dolor sit amet, adipiscing elit, \r\nsed diam nonummy nibh euismod tincidunt ut laoreet dolore vobiscum magna \r\naliquam erat volutpat. Ut wisi enim ad minim veniam, quis nostrud exerci \r\ntation ullamcorper suscipit lobortis nisl ut aliquip ex ea commodo consequat. \r\nDuis autem vel eum iriure dolor in hendrerit in vulputate velit esse molestie \r\nconsequat, vel illum dolore eu feugiat nulla facilisis at vero eros et accumsan\r\net iusto odio dignissim qui blandit praesent luptatum zzril delenit augue duis dolore \r\nte feugait nulla facilisi. Nam liber tempor cum soluta nobis eleifend option congue nihil \r\nimperdiet doming id quod mazim placerat facer possim assum. Typi non habent claritatem insitam; \r\nest usus legentis in iis qui facit eorum claritatem. Investigationes demonstraverunt lectores \r\nlegere me lius quod ii legunt saepius. Claritas est etiam processus dynamicus, qui sequitur\r\nmutationem consuetudium lectorum. Mirum est notare quam littera gothica, putamus \r\nparum claram, anteposuerit litterarum formas humanitatis per seacula quarta decima et quinta \r\ndecima. Eodem modo typi, qui nunc nobis videntur parum clari, fiant sollemnes in futurum.";
            var collection = Diff.Compute(a, b, new DiffOptions { Timeout = TimeSpan.FromSeconds(5) });
            var p = Patch.FromDiffs(collection);
            var result = p.Apply(a);
            await Assert.That(result.Text).IsEqualTo(b);
        }

        [Test]
        [MethodDataSource(typeof(DifferentialTests), nameof(DifferentialTests.Alphabets))]
        public async Task DefaultOptionsMatchOriginal(string alphabet, int maxLength)
        {
            var original = new Original.diff_match_patch { Diff_Timeout = 0 };
            foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 37 + maxLength, maxLength, alphabet))
            {
                // Without the line speed-up, the default options give the original's diff exactly.
                var characterDiff = Diff.Compute(a, b, new DiffOptions { LineSpeedup = false });
                await Assert.That(characterDiff.Select(d => (d.Operation.ToString().ToUpperInvariant(), d.Text))).IsEquivalentTo(original.diff_main(a, b, false).Select(d => (d.operation.ToString().ToUpperInvariant(), d.text)), CollectionOrdering.Matching);

                // With it (the default), the result is valid; see DefaultOptionsWithLineSpeedupMatch1_0.
                var lineSpeedupDiff = Diff.Compute(a, b);
                await Assert.That(lineSpeedupDiff.Text1()).IsEqualTo(a);
                await Assert.That(lineSpeedupDiff.Text2()).IsEqualTo(b);
            }
        }

        /// <summary>
        /// With the line speed-up, Diff.Compute does not always give the original's diff_main result: on this corpus,
        /// 178 of 1200 results differ from the original's, most only in how the original splits or leaves empty
        /// equalities, a few in where an edit sits. The hash pins the results to those of Diff.Compute 1.0.0
        /// (computed with Diff.Compute(a, b, 0f, true) at commit a6d0cc7), so that the 2.0 changes keep them.
        /// </summary>
        [Test]
        public async Task DefaultOptionsWithLineSpeedupMatch1_0()
        {
            var text = new StringBuilder();
            foreach (var row in DifferentialTests.Alphabets)
            {
                var (alphabet, maxLength) = row;
                foreach (var (a, b) in DifferentialTests.Pairs(alphabet.Length * 37 + maxLength, maxLength, alphabet))
                {
                    foreach (var d in Diff.Compute(a, b))
                        text.Append((char)d.Operation).Append(d.Text.Length).Append(':').Append(d.Text);
                    text.Append('\u0001');
                }
            }
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
            await Assert.That(hash).IsEqualTo("46F03FD946038C363205E67AA3CD7CC3700159B066583B7C04E3E3974F1AD0ED");
        }

        [Test]
        [Arguments(0)]
        [Arguments(-1)]
        public void ZeroOrNegativeTimeoutThrows(int milliseconds)
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                Diff.Compute("a", "b", new DiffOptions { Timeout = TimeSpan.FromMilliseconds(milliseconds) }));
        }

        [Test]
        public async Task CancelledTokenThrows()
        {
            await Assert.That(() => Diff.Compute("a", "b", null, new CancellationToken(true))).Throws<OperationCanceledException>();
            await Assert.That(() =>
                Diff.Compute("The quick brown fox.", "The slow brown dog.", new DiffOptions { Timeout = TimeSpan.FromSeconds(10) }, new CancellationToken(true))).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task CancellationDuringDiffThrows()
        {
            var (a, b) = LargeUnrelatedTexts();
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            await Assert.That(() => Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }, cts.Token)).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task TimeoutGivesValidDiff()
        {
            var (a, b) = LargeUnrelatedTexts();
            var timeout = TimeSpan.FromMilliseconds(100);

            var stopWatch = Stopwatch.StartNew();
            var diffs = Diff.Compute(a, b, new DiffOptions { LineSpeedup = false, Timeout = timeout });
            var elapsed = stopWatch.Elapsed;

            await Assert.That(diffs.Text1()).IsEqualTo(a);
            await Assert.That(diffs.Text2()).IsEqualTo(b);
            // The diff stops after the timeout. The upper bound is generous because shared CI runners can be slow;
            // without the timeout, this diff takes far longer.
            await Assert.That(timeout <= elapsed.Add(TimeSpan.FromMilliseconds(1))).IsTrue().Because($"Expected timeout < elapsed. Elapsed = {elapsed}, Timeout = {timeout}.");
            await Assert.That(TimeSpan.FromTicks(10 * timeout.Ticks) > elapsed).IsTrue().Because($"Expected elapsed < 10 * timeout. Elapsed = {elapsed}, Timeout = {timeout}.");
        }

        [Test]
        [Arguments("mouse", "sofas")]
        [Arguments("The quick brown fox jumps over the lazy dog.", "That quick brown fox jumped over a lazy dog.")]
        [Arguments("abcxxx", "xxxdef")]
        public async Task CleanupOptionsMatchCleanupMethods(string a, string b)
        {
            var diffs = Diff.Compute(a, b);
            await Assert.That(Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.None })).IsEqualTo(diffs);
            await Assert.That(Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.Semantic })).IsEqualTo(diffs.MakeHumanReadable());
            await Assert.That(Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.Efficiency })).IsEqualTo(diffs.OptimizeForMachineProcessing());
            await Assert.That(Diff.Compute(a, b, new DiffOptions { Cleanup = DiffCleanup.Efficiency, EditCost = 6 })).IsEqualTo(diffs.OptimizeForMachineProcessing(diffEditCost: 6));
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

        [Test]
        public async Task SimpleLinemodeSpeedup()
        {
            // Test the linemode speedup.
            // Must be long to pass the 100 char cutoff.
            var a =
                "1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n";
            var b =
                "abcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\nabcdefghij\n";
            await Assert.That(Diff.Compute(a, b, new DiffOptions { LineSpeedup = false })).IsEqualTo(Diff.Compute(a, b));
        }

        [Test]
        public async Task SingleLineModeSpeedup()
        {
            var a = "1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890";
            var b = "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij";
            await Assert.That(Diff.Compute(a, b, new DiffOptions { LineSpeedup = false })).IsEqualTo(Diff.Compute(a, b));
        }

        [Test]
        public async Task OverlapLineMode()
        {
            var a = "1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n1234567890\n";
            var b = "abcdefghij\n1234567890\n1234567890\n1234567890\nabcdefghij\n1234567890\n1234567890\n1234567890\nabcdefghij\n1234567890\n1234567890\n1234567890\nabcdefghij\n";
            var textsLinemode = RebuildTexts(Diff.Compute(a, b));
            var textsTextmode = RebuildTexts(Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }));
            await Assert.That(textsLinemode).IsEqualTo(textsTextmode);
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
