using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Orig = Net.Code.DiffMatchPatch.Original;

namespace Net.Code.DiffMatchPatch.Tests
{
    /// <summary>
    /// Randomized tests comparing this implementation against the original
    /// google diff-match-patch port (DiffMatchPatch.Original.cs).
    /// </summary>
    public class DifferentialTests
    {
        const int Iterations = 300;

        class OriginalBitap : Orig.diff_match_patch
        {
            public int Bitap(string text, string pattern, int loc) => match_bitap(text, pattern, loc);
        }

        static Orig.diff_match_patch NewOriginal() => new() { Diff_Timeout = 0 };

        static string RandomText(Random rnd, int maxLength, string alphabet)
        {
            var length = rnd.Next(maxLength + 1);
            var sb = new StringBuilder(length);
            for (var i = 0; i < length; i++)
                sb.Append(alphabet[rnd.Next(alphabet.Length)]);
            return sb.ToString();
        }

        static string Mutate(Random rnd, string text, string alphabet)
        {
            var sb = new StringBuilder(text);
            var edits = rnd.Next(1, 8);
            for (var e = 0; e < edits; e++)
            {
                var pos = rnd.Next(sb.Length + 1);
                switch (rnd.Next(3))
                {
                    case 0:
                        sb.Insert(pos, RandomText(rnd, 6, alphabet));
                        break;
                    case 1 when sb.Length > 0:
                        var len = Math.Min(rnd.Next(1, 6), sb.Length - Math.Min(pos, sb.Length - 1));
                        sb.Remove(Math.Min(pos, sb.Length - 1), len);
                        break;
                    default:
                        if (sb.Length > 0)
                            sb[Math.Min(pos, sb.Length - 1)] = alphabet[rnd.Next(alphabet.Length)];
                        break;
                }
            }
            return sb.ToString();
        }

        internal static IEnumerable<(string, string)> Pairs(int seed, int maxLength, string alphabet)
        {
            var rnd = new Random(seed);
            for (var i = 0; i < Iterations; i++)
            {
                var a = RandomText(rnd, maxLength, alphabet);
                var b = rnd.Next(4) == 0 ? RandomText(rnd, maxLength, alphabet) : Mutate(rnd, a, alphabet);
                yield return (a, b);
            }
        }

        static List<(string, string)> Normalize(IEnumerable<Diff> diffs)
            => diffs.Select(d => (d.Operation.ToString().ToUpperInvariant(), d.Text)).ToList();

        static List<(string, string)> Normalize(IEnumerable<Orig.Diff> diffs)
            => diffs.Select(d => (d.operation.ToString().ToUpperInvariant(), d.text)).ToList();

        static async Task AssertValid(string a, string b, IEnumerable<Diff> diffs, bool noAdjacentDuplicates = true)
        {
            var list = diffs.ToList();
            await Assert.That(list.Text1()).IsEqualTo(a);
            await Assert.That(list.Text2()).IsEqualTo(b);
            await Assert.That(list).DoesNotContain(d => d.IsEmpty);
            if (!noAdjacentDuplicates) return;
            for (var i = 1; i < list.Count; i++)
                await Assert.That(list[i].Operation == list[i - 1].Operation).IsFalse().Because($"adjacent {list[i].Operation} diffs at {i}");
        }

        /// <summary>
        /// The text and the per-fragment success flags, in order, are those of the original's <c>patch_apply</c>.
        /// </summary>
        static async Task AssertMatchesOriginal(object[] expected, PatchList patches, PatchApplyResult actual, MatchSettings match)
        {
            await Assert.That(actual.Text).IsEqualTo((string)expected[0]);
            await Assert.That(actual.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray()).IsEquivalentTo((bool[])expected[1], CollectionOrdering.Matching);
            await AssertConsistent(patches, actual, match);
        }

        static async Task AssertConsistent(PatchList patches, PatchApplyResult result, MatchSettings match)
        {
            await Assert.That(result.Patches.Length).IsEqualTo(patches.Count);
            for (var i = 0; i < result.Patches.Length; i++)
            {
                var outcome = result.Patches[i];
                await Assert.That(outcome.PatchIndex).IsEqualTo(i);
                foreach (var f in outcome.Fragments)
                    await Assert.That(f.Status).IsNotEqualTo(PatchApplyStatus.Partial);
                if (outcome.Status == PatchApplyStatus.Failed)
                {
                    await Assert.That(outcome.FailureReason).IsNotEqualTo(PatchFailureReason.None);
                    await Assert.That(outcome.ActualStart).IsNull();
                    await Assert.That(outcome.ResultStart).IsNull();
                    continue;
                }
                if (outcome.Fragments.IsEmpty) continue;
                await Assert.That(outcome.FailureReason != PatchFailureReason.None).IsEqualTo(outcome.Status == PatchApplyStatus.Partial);
                await Assert.That(outcome.Drift).IsEqualTo(outcome.ActualStart - outcome.ExpectedStart);
                await Assert.That(outcome.MatchScore!.Value).IsBetween(0.0, match.MatchThreshold).Inclusive();
                if (outcome.Status == PatchApplyStatus.Exact)
                    await Assert.That(outcome.EditDistance).IsEqualTo(0);
                await Assert.That(outcome.ResultStart!.Value).IsBetween(0, result.Text.Length).Inclusive();
                await Assert.That(outcome.ResultLength!.Value).IsBetween(0, result.Text.Length - outcome.ResultStart.Value).Inclusive();
            }
            await Assert.That(result.AllApplied).IsEqualTo(result.Patches.All(p => p.Status is PatchApplyStatus.Exact or PatchApplyStatus.Fuzzy));
        }

        public static List<(string, int)> Alphabets => new()
        {
            ("ab", 40),
            ("abc \n", 300),
            ("abcdefghij\n", 2000),
            // whitespace, line breaks and punctuation exercise the semantic scoring
            ("ab \r\n\t.,", 400),
        };

        [Test]
        [MethodDataSource(nameof(Alphabets))]
        public async Task Compute_MatchesOriginal(string alphabet, int maxLength)
        {
            var dmp = NewOriginal();
            foreach (var (a, b) in Pairs(alphabet.Length * 31 + maxLength, maxLength, alphabet))
            {
                foreach (var checklines in new[] { false, true })
                {
                    var actual = Diff.Compute(a, b, new DiffOptions { LineSpeedup = checklines });
                    await AssertValid(a, b, actual);
                    // In line mode the original port can emit empty diffs, so only compare char mode exactly.
                    if (!checklines)
                        await Assert.That(Normalize(actual)).IsEquivalentTo(Normalize(dmp.diff_main(a, b, false)), CollectionOrdering.Matching);
                }
            }
        }

        [Test]
        [MethodDataSource(nameof(Alphabets))]
        public async Task ComputeWithHalfMatch_MatchesOriginal(string alphabet, int maxLength)
        {
            // A (large) timeout enables the half-match speedup in both implementations.
            var dmp = new Orig.diff_match_patch { Diff_Timeout = 1000f };
            foreach (var (a, b) in Pairs(alphabet.Length * 13 + maxLength, maxLength, alphabet))
            {
                foreach (var checklines in new[] { false, true })
                {
                    var actual = Diff.Compute(a, b, new DiffOptions { LineSpeedup = checklines, Timeout = TimeSpan.FromSeconds(1000) });
                    await AssertValid(a, b, actual);
                    if (!checklines)
                        await Assert.That(Normalize(actual)).IsEquivalentTo(Normalize(dmp.diff_main(a, b, false)), CollectionOrdering.Matching);
                }
            }
        }

        [Test]
        [MethodDataSource(nameof(Alphabets))]
        public async Task Cleanup_MatchesOriginal(string alphabet, int maxLength)
        {
            var dmp = NewOriginal();
            foreach (var (a, b) in Pairs(alphabet.Length * 17 + maxLength, maxLength, alphabet))
            {
                var semantic = dmp.diff_main(a, b, false);
                dmp.diff_cleanupSemantic(semantic);
                var humanReadable = Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }).MakeHumanReadable();
                // semantic cleanup may legitimately leave adjacent edits of the same kind (as does the original)
                await AssertValid(a, b, humanReadable, noAdjacentDuplicates: false);
                await Assert.That(Normalize(humanReadable)).IsEquivalentTo(Normalize(semantic), CollectionOrdering.Matching);

                var efficiency = dmp.diff_main(a, b, false);
                dmp.diff_cleanupEfficiency(efficiency);
                var actual = Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }).OptimizeForMachineProcessing();
                await AssertValid(a, b, actual, noAdjacentDuplicates: false);
                await Assert.That(Normalize(actual)).IsEquivalentTo(Normalize(efficiency), CollectionOrdering.Matching);
                await Assert.That(actual.ToDelta()).IsEqualTo(dmp.diff_toDelta(efficiency));
            }
        }

        [Test]
        [MethodDataSource(nameof(Alphabets))]
        public async Task Patch_MatchesOriginal(string alphabet, int maxLength)
        {
            var dmp = NewOriginal();
            var rnd = new Random(42);
            foreach (var (a, b) in Pairs(alphabet.Length * 7 + maxLength, maxLength, alphabet))
            {
                // Patch.Compute must produce patches that turn a into b.
                var patches = Patch.Compute(a, b);
                var roundTrip = patches.Apply(a);
                await Assert.That(roundTrip.Text).IsEqualTo(b);
                await AssertConsistent(patches, roundTrip, MatchSettings.Default);
                // Applied to their own source text, the patches are found verbatim where they are expected.
                foreach (var p in roundTrip.Patches)
                {
                    await Assert.That(p.Status).IsEqualTo(PatchApplyStatus.Exact);
                    await Assert.That(p.Drift).IsEqualTo(0);
                }

                // Patch construction from the same diffs must match the original exactly.
                // (Diffs are not compared because the original can emit empty diffs in line mode.)
                var diffs = Diff.Compute(a, b).MakeHumanReadable().OptimizeForMachineProcessing();
                var originalDiffs = diffs
                    .Select(d => new Orig.Diff((Orig.Operation)Enum.Parse(typeof(Orig.Operation), d.Operation.ToString().ToUpperInvariant()), d.Text))
                    .ToList();
                var expectedPatches = dmp.patch_make(a, originalDiffs);
                var patchText = dmp.patch_toText(expectedPatches);
                await Assert.That(Patch.FromDiffs(a, diffs).ToText()).IsEqualTo(patchText);

                // Apply the same patch text to a slightly different text to exercise fuzzy matching (bitap).
                var target = Mutate(rnd, a, alphabet);
                var expected = dmp.patch_apply(dmp.patch_fromText(patchText), target);
                var parsed = PatchList.Parse(patchText);
                var actual = parsed.Apply(target);
                await AssertMatchesOriginal(expected, parsed, actual, MatchSettings.Default);
                // The first patch is matched against the target itself: when exact, its text is there verbatim.
                if (actual.Patches.Length > 0 && actual.Patches[0] is { Status: PatchApplyStatus.Exact, Fragments.Length: 1, ActualStart: int start })
                    await Assert.That(target[start..]).StartsWith(parsed[0].Diffs.Text1());
            }
        }

        [Test]
        [Arguments((short)1)]
        [Arguments((short)2)]
        [Arguments((short)8)]
        public async Task Patch_WithPatchMargin_MatchesOriginal(short margin)
        {
            var dmp = NewOriginal();
            dmp.Patch_Margin = margin;
            var rnd = new Random(7);
            const string alphabet = "abcdefghijklmnopqrstuvwxyz ";
            var settings = PatchSettings.Default with { PatchMargin = margin };
            foreach (var (a, b) in Pairs(200, 400, alphabet))
            {
                var diffs = Diff.Compute(a, b).MakeHumanReadable().OptimizeForMachineProcessing();
                var originalDiffs = diffs
                    .Select(d => new Orig.Diff((Orig.Operation)Enum.Parse(typeof(Orig.Operation), d.Operation.ToString().ToUpperInvariant()), d.Text))
                    .ToList();
                var patchText = dmp.patch_toText(dmp.patch_make(a, originalDiffs));
                await Assert.That(Patch.FromDiffs(a, diffs, margin).ToText()).IsEqualTo(patchText);

                var target = Mutate(rnd, a, alphabet);
                var expected = dmp.patch_apply(dmp.patch_fromText(patchText), target);
                var parsed = PatchList.Parse(patchText);
                await AssertMatchesOriginal(expected, parsed, parsed.Apply(target, MatchSettings.Default, settings), MatchSettings.Default);
            }
        }

        [Test]
        [Arguments("ab", 60)]
        [Arguments("abcdef", 500)]
        [Arguments("abcdefghijklmnopqrstuvwxyz ", 3000)]
        public async Task Bitap_MatchesOriginal(string alphabet, int maxLength)
        {
            var original = new OriginalBitap();
            var bitap = new BitapAlgorithm(new MatchSettings(original.Match_Threshold, original.Match_Distance));
            var rnd = new Random(alphabet.Length + maxLength);
            for (var i = 0; i < Iterations; i++)
            {
                var text = RandomText(rnd, maxLength, alphabet);
                if (text.Length == 0) continue;
                var start = rnd.Next(text.Length);
                var length = Math.Min(rnd.Next(1, Constants.MatchMaxBits + 1), text.Length - start);
                var pattern = rnd.Next(2) == 0
                    ? Mutate(rnd, text.Substring(start, length), alphabet)
                    : RandomText(rnd, Constants.MatchMaxBits, alphabet);
                if (pattern.Length == 0 || pattern.Length > Constants.MatchMaxBits) continue;
                var loc = Math.Max(0, Math.Min(text.Length, start + rnd.Next(-20, 20)));
                await Assert.That(bitap.Match(text, pattern, loc).Index).IsEqualTo(original.Bitap(text, pattern, loc));
            }
        }

        [Test]
        [Arguments("@@ -1,2 +1,2 @@\n ab\n", "ab")]
        [Arguments("@@ -1,2 +1,2 @@\n ab\n", "xxab")]
        [Arguments("@@ -1,3 +1,4 @@\n a\n+X\n b\n", "ab")]
        public async Task PaddedSinglePatch_MatchesOriginal(string patchText, string target)
        {
            // A single patch whose context is shorter than the padding is padded at both ends, the end after the front.
            var dmp = NewOriginal();
            var expected = dmp.patch_apply(dmp.patch_fromText(patchText), target);
            var parsed = PatchList.Parse(patchText);
            await AssertMatchesOriginal(expected, parsed, parsed.Apply(target), MatchSettings.Default);
        }

        [Test]
        public async Task CleanupSemantic_DoesNotDuplicateText()
        {
            // CleanupSemanticLossless used to emit the shifted second equality and then the original one again.
            const string a = "babaaabb", b = "bbabbbaab";
            var diffs = Diff.Compute(a, b, new DiffOptions { LineSpeedup = false }).MakeHumanReadable();
            await Assert.That(diffs.Text1()).IsEqualTo(a);
            await Assert.That(diffs.Text2()).IsEqualTo(b);
        }

        [Test]
        public async Task PatchCompute_KeepsSmallEqualityThatMatchesLastDiff()
        {
            // A small equality with the same text as the final diff used to be mistaken for the last diff and dropped.
            var diffs = new[] { Diff.Equal("x"), Diff.Delete("a"), Diff.Equal("b"), Diff.Insert("c"), Diff.Equal("b") };
            var patches = Patch.FromDiffs("xabb", diffs);
            var result = patches.Apply("xabb");
            await Assert.That(result.Text).IsEqualTo("xbcb");
            await Assert.That(result.AllApplied).IsTrue();
            await Assert.That(patches.ToText()).IsEqualTo("@@ -1,4 +1,4 @@\n x\n-a\n b\n+c\n b\n");
        }
    }
}
