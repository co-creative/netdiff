using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class Diff_ValidationTests
    {
        [Test]
        public void NullTextThrows()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => Diff.Equal((string)null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => Diff.Insert((string)null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => Diff.Delete((string)null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => new Diff(Operation.Equal, null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => _ = Diff.Equal("a") with { Text = null! });
        }

        [Test]
        public void UndefinedOperationThrows()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Diff((Operation)'x', "a"));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = Diff.Equal("a") with { Operation = default });
        }

        [Test]
        public void ComputeValidatesTexts()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => Diff.Compute(null!, "b"));
            Assert.ThrowsExactly<ArgumentNullException>(() => Diff.Compute("a", null!));
        }

        [Test]
        public async Task ComputeValidatesOptions()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { EditCost = -1 }));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { Timeout = TimeSpan.FromSeconds(-1) }));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { Granularity = (DiffGranularity)42 }));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Diff.Compute("a", "b", new DiffOptions { Cleanup = (DiffCleanup)42 }));
            await Assert.That(Diff.Compute("a", "b", new DiffOptions { EditCost = 0 }).Count).IsEqualTo(2);
        }
    }

    public class DiffList_ValidationTests
    {
        [Test]
        public void NullDiffsThrow()
        {
            IEnumerable<Diff> diffs = null!;
            Assert.ThrowsExactly<ArgumentNullException>(() => diffs.Text1());
            Assert.ThrowsExactly<ArgumentNullException>(() => diffs.Text2());
            Assert.ThrowsExactly<ArgumentNullException>(() => diffs.PrettyHtml());
            Assert.ThrowsExactly<ArgumentNullException>(() => diffs.ToDelta());
            Assert.ThrowsExactly<ArgumentNullException>(() => diffs.MakeHumanReadable());
            Assert.ThrowsExactly<ArgumentNullException>(() => diffs.OptimizeForMachineProcessing());
        }

        [Test]
        public void FromDeltaNullArgumentsThrow()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => DiffList.FromDelta(null!, "=1"));
            Assert.ThrowsExactly<ArgumentNullException>(() => DiffList.FromDelta("a", null!));
        }

        [Test]
        public void NegativeEditCostThrows()
        {
            var diffs = new[] { Diff.Delete("a"), Diff.Insert("b") };
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => diffs.OptimizeForMachineProcessing(-1));
        }
    }

    public class Patch_ValidationTests
    {
        [Test]
        public void DefaultDiffsThrow()
        {
            Assert.ThrowsExactly<ArgumentException>(() => new Patch(0, 0, 0, 0, default));
            var patch = new Patch(0, 0, 0, 0, ImmutableArray<Diff>.Empty);
            Assert.ThrowsExactly<ArgumentException>(() => _ = patch with { Diffs = default });
        }

        [Test]
        public void ComputeValidatesArguments()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => Patch.Compute(null!, "b"));
            Assert.ThrowsExactly<ArgumentNullException>(() => Patch.Compute("a", null!));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Patch.Compute("a", "b", new PatchOptions { Timeout = TimeSpan.Zero }));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Patch.Compute("a", "b", new PatchOptions { EditCost = -1 }));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Patch.Compute("a", "b", new PatchOptions { Margin = -1 }));
        }

        [Test]
        public void FromDiffsValidatesArguments()
        {
            var diffs = new[] { Diff.Equal("a"), Diff.Insert("b") };
            Assert.ThrowsExactly<ArgumentNullException>(() => Patch.FromDiffs(null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => Patch.FromDiffs(null!, diffs));
            Assert.ThrowsExactly<ArgumentNullException>(() => Patch.FromDiffs("a", null!));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Patch.FromDiffs("a", diffs, -1));
        }

        [Test]
        public async Task ZeroMarginMakesPatchesWithoutContext()
        {
            // The original loops forever here: it grows the context of an insertion by the margin until it is unique.
            var patches = Patch.Compute("abcabc", "abcXabc", new PatchOptions { Margin = 0 });
            await Assert.That(patches.ToText()).IsEqualTo("@@ -3,0 +4 @@\n+X\n");
            await Assert.That(patches.Apply("abcabc", patchSettings: PatchSettings.Default with { PatchMargin = 0 }).Text).IsEqualTo("abcXabc");
        }
    }

    public class PatchList_ValidationTests
    {
        [Test]
        public void NullArgumentsThrow()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => PatchList.Create(null!));
            Assert.ThrowsExactly<ArgumentException>(() => PatchList.Create(new Patch[] { null! }));
            Assert.ThrowsExactly<ArgumentNullException>(() => PatchList.Parse(null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => Patch.Compute("a", "b").Apply(null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => PatchList.Empty.Apply(null!));
        }

        [Test]
        [Arguments(-0.1f, 1000, 0.5f, 4)]
        [Arguments(1.5f, 1000, 0.5f, 4)]
        [Arguments(float.NaN, 1000, 0.5f, 4)]
        [Arguments(0.5f, -1, 0.5f, 4)]
        [Arguments(0.5f, 1000, -0.1f, 4)]
        [Arguments(0.5f, 1000, 1.1f, 4)]
        [Arguments(0.5f, 1000, 0.5f, -1)]
        [Arguments(0.5f, 1000, 0.5f, 16)]
        public void InvalidSettingsThrow(float matchThreshold, int matchDistance, float patchDeleteThreshold, int patchMargin)
        {
            var patches = Patch.Compute("The quick brown fox.", "The slow brown dog.");
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                patches.Apply("The quick brown fox.", new MatchSettings(matchThreshold, matchDistance), new PatchSettings(patchDeleteThreshold, patchMargin)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                PatchList.Empty.Apply("abc", new MatchSettings(matchThreshold, matchDistance), new PatchSettings(patchDeleteThreshold, patchMargin)));
        }

        [Test]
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
        private static async Task<Task<PatchApplyResult>> RunGuarded(Func<PatchApplyResult> apply)
        {
            var task = Task.Run(apply);
            var returned = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(30))) == task;
            await Assert.That(returned).IsTrue().Because("Apply did not return.");
            return task;
        }

        [Test]
        public async Task PatchMarginOfHalfTheBitapWidthThrows()
        {
            var patches = Patch.Compute(LongText1, LongText2);
            await Assert.That(patches).Contains(p => p.Length1 > 32);

            var task = await RunGuarded(() => patches.Apply(LongText1, patchSettings: PatchSettings.Default with { PatchMargin = 16 }));

            await Assert.That(task.Exception?.InnerException).IsTypeOf<ArgumentOutOfRangeException>();
        }

        [Test]
        public async Task PatchMarginBelowHalfTheBitapWidthSplitsLongPatches()
        {
            var patches = Patch.Compute(LongText1, LongText2);
            await Assert.That(patches).Contains(p => p.Length1 > 32);

            var task = await RunGuarded(() => patches.Apply(LongText1, patchSettings: PatchSettings.Default with { PatchMargin = 15 }));

            var result = await task;
            await Assert.That(result.Text).IsEqualTo(LongText2);
            await Assert.That(result.Patches).Contains(p => p.Fragments.Length > 1);
            await Assert.That(result.AllApplied).IsTrue();
        }
    }
}
