using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class Diff_ValidationTests
    {
        [Fact]
        public void NullTextThrows()
        {
            Assert.Throws<ArgumentNullException>(() => Diff.Equal((string)null!));
            Assert.Throws<ArgumentNullException>(() => Diff.Insert((string)null!));
            Assert.Throws<ArgumentNullException>(() => Diff.Delete((string)null!));
            Assert.Throws<ArgumentNullException>(() => new Diff(Operation.Equal, null!));
            Assert.Throws<ArgumentNullException>(() => Diff.Equal("a") with { Text = null! });
        }

        [Fact]
        public void UndefinedOperationThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Diff((Operation)'x', "a"));
            Assert.Throws<ArgumentOutOfRangeException>(() => Diff.Equal("a") with { Operation = default });
        }

        [Fact]
        public void ComputeValidatesTexts()
        {
            Assert.Throws<ArgumentNullException>(() => Diff.Compute(null!, "b"));
            Assert.Throws<ArgumentNullException>(() => Diff.Compute("a", null!));
        }

        [Fact]
        public void ComputeValidatesOptions()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { EditCost = -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { Timeout = TimeSpan.FromSeconds(-1) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { Granularity = (DiffGranularity)42 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { Cleanup = (DiffCleanup)42 }));
            Assert.Equal(2, Diff.Compute("a", "b", new DiffOptions { EditCost = 0 }).Count);
        }
    }

    public class DiffList_ValidationTests
    {
        [Fact]
        public void NullDiffsThrow()
        {
            IEnumerable<Diff> diffs = null!;
            Assert.Throws<ArgumentNullException>(() => diffs.Text1());
            Assert.Throws<ArgumentNullException>(() => diffs.Text2());
            Assert.Throws<ArgumentNullException>(() => diffs.PrettyHtml());
            Assert.Throws<ArgumentNullException>(() => diffs.ToDelta());
            Assert.Throws<ArgumentNullException>(() => diffs.MakeHumanReadable());
            Assert.Throws<ArgumentNullException>(() => diffs.OptimizeForMachineProcessing());
        }

        [Fact]
        public void FromDeltaNullArgumentsThrow()
        {
            Assert.Throws<ArgumentNullException>(() => DiffList.FromDelta(null!, "=1"));
            Assert.Throws<ArgumentNullException>(() => DiffList.FromDelta("a", null!));
        }

        [Fact]
        public void NegativeEditCostThrows()
        {
            var diffs = new[] { Diff.Delete("a"), Diff.Insert("b") };
            Assert.Throws<ArgumentOutOfRangeException>(() => diffs.OptimizeForMachineProcessing(-1));
        }
    }

    public class Patch_ValidationTests
    {
        [Fact]
        public void DefaultDiffsThrow()
        {
            Assert.Throws<ArgumentException>(() => new Patch(0, 0, 0, 0, default));
            var patch = new Patch(0, 0, 0, 0, ImmutableArray<Diff>.Empty);
            Assert.Throws<ArgumentException>(() => patch with { Diffs = default });
        }

        [Fact]
        public void ComputeValidatesArguments()
        {
            Assert.Throws<ArgumentNullException>(() => Patch.Compute(null!, "b"));
            Assert.Throws<ArgumentNullException>(() => Patch.Compute("a", null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => Patch.Compute("a", "b", new PatchOptions { Timeout = TimeSpan.Zero }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Patch.Compute("a", "b", new PatchOptions { EditCost = -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Patch.Compute("a", "b", new PatchOptions { Margin = -1 }));
        }

        [Fact]
        public void FromDiffsValidatesArguments()
        {
            var diffs = new[] { Diff.Equal("a"), Diff.Insert("b") };
            Assert.Throws<ArgumentNullException>(() => Patch.FromDiffs(null!));
            Assert.Throws<ArgumentNullException>(() => Patch.FromDiffs(null!, diffs));
            Assert.Throws<ArgumentNullException>(() => Patch.FromDiffs("a", null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => Patch.FromDiffs("a", diffs, -1));
        }

        [Fact]
        public void ZeroMarginMakesPatchesWithoutContext()
        {
            // The original loops forever here: it grows the context of an insertion by the margin until it is unique.
            var patches = Patch.Compute("abcabc", "abcXabc", new PatchOptions { Margin = 0 });
            Assert.Equal("@@ -3,0 +4 @@\n+X\n", patches.ToText());
            Assert.Equal("abcXabc", patches.Apply("abcabc", patchSettings: PatchSettings.Default with { PatchMargin = 0 }).newText);
        }
    }

    public class PatchList_ValidationTests
    {
        [Fact]
        public void NullArgumentsThrow()
        {
            Assert.Throws<ArgumentNullException>(() => PatchList.Create(null!));
            Assert.Throws<ArgumentException>(() => PatchList.Create(new Patch[] { null! }));
            Assert.Throws<ArgumentNullException>(() => PatchList.Parse(null!));
            Assert.Throws<ArgumentNullException>(() => Patch.Compute("a", "b").Apply(null!));
            Assert.Throws<ArgumentNullException>(() => PatchList.Empty.Apply(null!));
        }

        [Theory]
        [InlineData(-0.1f, 1000, 0.5f, 4)]
        [InlineData(1.5f, 1000, 0.5f, 4)]
        [InlineData(float.NaN, 1000, 0.5f, 4)]
        [InlineData(0.5f, -1, 0.5f, 4)]
        [InlineData(0.5f, 1000, -0.1f, 4)]
        [InlineData(0.5f, 1000, 1.1f, 4)]
        [InlineData(0.5f, 1000, 0.5f, -1)]
        [InlineData(0.5f, 1000, 0.5f, 16)]
        public void InvalidSettingsThrow(float matchThreshold, int matchDistance, float patchDeleteThreshold, int patchMargin)
        {
            var patches = Patch.Compute("The quick brown fox.", "The slow brown dog.");
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                patches.Apply("The quick brown fox.", new MatchSettings(matchThreshold, matchDistance), new PatchSettings(patchDeleteThreshold, patchMargin)));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PatchList.Empty.Apply("abc", new MatchSettings(matchThreshold, matchDistance), new PatchSettings(patchDeleteThreshold, patchMargin)));
        }

        [Fact]
        public void BoundarySettingsAreValid()
        {
            var patches = Patch.Compute("The quick brown fox.", "The slow brown dog.");
            patches.Apply("The quick brown fox.", new MatchSettings(0f, 0), new PatchSettings(0f, 0));
            patches.Apply("The quick brown fox.", new MatchSettings(1f, int.MaxValue), new PatchSettings(1f, 8));
        }

        private const string LongText1 = "abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string LongText2 = "abcdefghij-changed-in-the-middle-so-the-patch-is-long-UVWXYZ";

        /// <summary>
        /// Runs <paramref name="apply"/> on another thread so that a hang (as in SplitMax with a margin of 16 or more,
        /// divergence V8) fails the test instead of blocking the suite.
        /// </summary>
        private static Task<(string newText, bool[] results)> RunGuarded(Func<(string, bool[])> apply)
        {
            var task = Task.Run(apply);
            Assert.True(((IAsyncResult)task).AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(30)), "Apply did not return.");
            return task;
        }

        [Fact]
        public void PatchMarginOfHalfTheBitapWidthThrows()
        {
            var patches = Patch.Compute(LongText1, LongText2);
            Assert.Contains(patches, p => p.Length1 > 32);

            var task = RunGuarded(() => patches.Apply(LongText1, patchSettings: PatchSettings.Default with { PatchMargin = 16 }));

            Assert.IsType<ArgumentOutOfRangeException>(task.Exception?.InnerException);
        }

        [Fact]
        public void PatchMarginBelowHalfTheBitapWidthSplitsLongPatches()
        {
            var patches = Patch.Compute(LongText1, LongText2);
            Assert.Contains(patches, p => p.Length1 > 32);

            var task = RunGuarded(() => patches.Apply(LongText1, patchSettings: PatchSettings.Default with { PatchMargin = 15 }));

            Assert.Equal(LongText2, task.Result.newText);
            Assert.True(task.Result.results.Length > 1, "the patch was split");
            Assert.All(task.Result.results, Assert.True);
        }
    }
}
