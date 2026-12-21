using System;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class PatchApplyTests
    {
        const string Fox = "The quick brown fox jumps over the lazy dog.";
        const string FoxChanged = "That quick brown fox jumped over a lazy dog.";
        const string Hello = "Hello world.";
        const string HelloBrave = "Hello brave world.";

        [Test]
        public async Task EmptyPatchList()
        {
            var result = PatchList.Empty.Apply("abc");
            await Assert.That(result.Text).IsEqualTo("abc");
            await Assert.That(result.Patches).IsEmpty();
            await Assert.That(result.AllApplied).IsTrue();
        }

        [Test]
        [Arguments(Fox)]
        [Arguments("The quick red rabbit jumps over the tired tiger.")]
        [Arguments("I am the very model of a modern major general.")]
        [Arguments("")]
        public async Task OneOutcomePerPatch(string target)
        {
            var patches = Patch.Compute(Fox, FoxChanged);
            await Assert.That(patches.Count).IsEqualTo(2);
            var result = patches.Apply(target);
            await Assert.That(result.Patches.Select(p => p.PatchIndex)).IsEquivalentTo(new[] { 0, 1 }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task OriginalFuzzyExample()
        {
            var result = Patch.Compute(Fox, FoxChanged).Apply("The quick red rabbit jumps over the tired tiger.");
            await Assert.That(result.Text).IsEqualTo("That quick red rabbit jumped over a tired tiger.");
            foreach (var p in result.Patches)
                await Assert.That(p.Status).IsEqualTo(PatchApplyStatus.Fuzzy);
            await Assert.That(result.AllApplied).IsTrue();
        }

        [Test]
        public async Task ExactAtExpectedLocation()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply(Hello);
            await Assert.That(result.Text).IsEqualTo(HelloBrave);
            var outcome = await Assert.That(result.Patches).HasSingleItem();
            await Assert.That(outcome.Status).IsEqualTo(PatchApplyStatus.Exact);
            await Assert.That(outcome.FailureReason).IsEqualTo(PatchFailureReason.None);
            await Assert.That(outcome.Fragments).HasSingleItem();
            await Assert.That(outcome.ExpectedStart).IsEqualTo(0);
            await Assert.That(outcome.ActualStart).IsEqualTo(0);
            await Assert.That(outcome.Drift).IsEqualTo(0);
            await Assert.That(outcome.EditDistance).IsEqualTo(0);
            await Assert.That(outcome.MatchScore).IsEqualTo(0.0);
        }

        [Test]
        public async Task ExactAtShiftedLocation()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply("Preface. Hello world.");
            await Assert.That(result.Text).IsEqualTo("Preface. Hello brave world.");
            var outcome = await Assert.That(result.Patches).HasSingleItem();
            await Assert.That(outcome.Status).IsEqualTo(PatchApplyStatus.Exact);
            await Assert.That(outcome.ExpectedStart).IsEqualTo(0);
            await Assert.That(outcome.ActualStart).IsEqualTo(9);
            await Assert.That(outcome.Drift).IsEqualTo(9);
            await Assert.That(outcome.EditDistance).IsEqualTo(0);
            await Assert.That(outcome.MatchScore).IsNotNull();
            await Assert.That(outcome.MatchScore!.Value).IsBetween(double.Epsilon, MatchSettings.Default.MatchThreshold).Inclusive();
        }

        [Test]
        public async Task PaddedPatchNearStartIsExact()
        {
            var result = Patch.Compute(Fox, FoxChanged).Apply("Preface. " + Fox);
            await Assert.That(result.Text).IsEqualTo("Preface. " + FoxChanged);
            var first = result.Patches[0];
            await Assert.That(first.Status).IsEqualTo(PatchApplyStatus.Exact);
            await Assert.That(first.ExpectedStart).IsEqualTo(0);
            await Assert.That(first.ActualStart).IsEqualTo(9);
            await Assert.That(first.Drift).IsEqualTo(9);
            await Assert.That(first.EditDistance).IsEqualTo(0);
        }

        [Test]
        public async Task SplitPatchPaddedAtBothEndsIsExact()
        {
            // One patch longer than 32 characters, padded at both ends, is split into fragments whose context
            // includes padding; applied 9 characters further on, every fragment is found verbatim.
            const string source = "x1234567890123456789012345678901234567890123456789012345678901234567890y";
            var patches = Patch.Compute(source, "xabcy");
            var result = patches.Apply("Preface. " + source);
            await Assert.That(result.Text).IsEqualTo("Preface. xabcy");
            var outcome = await Assert.That(result.Patches).HasSingleItem();
            await Assert.That(outcome.Fragments.Length > 1).IsTrue();
            foreach (var f in outcome.Fragments)
            {
                await Assert.That(f.Status).IsEqualTo(PatchApplyStatus.Exact);
                await Assert.That(f.EditDistance).IsEqualTo(0);
            }
            // Later fragments are expected where the drift of the earlier ones puts them.
            await Assert.That(outcome.Fragments[0].Drift).IsEqualTo(9);
            foreach (var f in outcome.Fragments.Skip(1))
                await Assert.That(f.Drift).IsEqualTo(0);
            await Assert.That(outcome.Status).IsEqualTo(PatchApplyStatus.Exact);
            await Assert.That(outcome.ExpectedStart).IsEqualTo(0);
            await Assert.That(outcome.ActualStart).IsEqualTo(9);
            await Assert.That(outcome.ResultStart).IsEqualTo(9);
            await Assert.That(outcome.ResultLength).IsEqualTo(5);
        }

        [Test]
        public async Task PaddedPatchOneCharacterLaterIsExact()
        {
            var result = Patch.Compute(Fox, FoxChanged).Apply("X" + Fox);
            await Assert.That(result.Text).IsEqualTo("X" + FoxChanged);
            var first = result.Patches[0];
            await Assert.That(first.Status).IsEqualTo(PatchApplyStatus.Exact);
            await Assert.That(first.ExpectedStart).IsEqualTo(0);
            await Assert.That(first.ActualStart).IsEqualTo(1);
            await Assert.That(first.Drift).IsEqualTo(1);
            await Assert.That(first.EditDistance).IsEqualTo(0);
        }

        [Test]
        public async Task FuzzyMatch()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply("Hello wrld.");
            await Assert.That(result.Text).IsEqualTo("Hello brave wrld.");
            var outcome = await Assert.That(result.Patches).HasSingleItem();
            await Assert.That(outcome.Status).IsEqualTo(PatchApplyStatus.Fuzzy);
            await Assert.That(outcome.FailureReason).IsEqualTo(PatchFailureReason.None);
            await Assert.That(outcome.EditDistance > 0).IsTrue();
        }

        [Test]
        public async Task FailedPatches()
        {
            const string target = "I am the very model of a modern major general.";
            var result = Patch.Compute(Fox, FoxChanged).Apply(target);
            await Assert.That(result.Text).IsEqualTo(target);
            await Assert.That(result.Patches.Length).IsEqualTo(2);
            foreach (var p in result.Patches)
            {
                await Assert.That(p.Status).IsEqualTo(PatchApplyStatus.Failed);
                await Assert.That(p.FailureReason).IsEqualTo(PatchFailureReason.NoMatch);
                await Assert.That(p.ActualStart).IsNull();
                await Assert.That(p.Drift).IsNull();
                await Assert.That(p.MatchScore).IsNull();
                await Assert.That(p.EditDistance).IsNull();
                await Assert.That(p.ResultStart).IsNull();
                await Assert.That(p.ResultLength).IsNull();
            }
            await Assert.That(result.AllApplied).IsFalse();
        }

        [Test]
        public async Task PartiallyAppliedLargeDeletion()
        {
            var patches = Patch.Compute("x1234567890123456789012345678901234567890123456789012345678901234567890y", "xabcy");
            var result = patches.Apply("x12345678901234567890---------------++++++++++---------------12345678901234567890y");
            await Assert.That(result.Text).IsEqualTo("xabc12345678901234567890---------------++++++++++---------------12345678901234567890y");
            var outcome = await Assert.That(result.Patches).HasSingleItem();
            await Assert.That(outcome.Status).IsEqualTo(PatchApplyStatus.Partial);
            await Assert.That(outcome.Fragments.Length).IsEqualTo(2);
            await Assert.That(outcome.Fragments[0].Status).IsEqualTo(PatchApplyStatus.Failed);
            await Assert.That(outcome.Fragments[0].FailureReason).IsEqualTo(PatchFailureReason.ContentMismatch);
            await Assert.That(outcome.Fragments[1].Status).IsNotEqualTo(PatchApplyStatus.Failed);
            await Assert.That(outcome.FailureReason).IsNotEqualTo(PatchFailureReason.None);
            await Assert.That(outcome.FailureReason).IsEqualTo(outcome.Fragments[0].FailureReason);
            await Assert.That(result.AllApplied).IsFalse();
        }

        [Test]
        public async Task ResultRangeOfShiftedPatch()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply("Preface. Hello world.");
            var outcome = await Assert.That(result.Patches).HasSingleItem();
            await Assert.That(outcome.ResultStart).IsEqualTo(9);
            await Assert.That(outcome.ResultLength).IsEqualTo(18);
            await Assert.That(result.Text.Substring(9, 18)).IsEqualTo(HelloBrave);
        }

        [Test]
        public async Task ResultRangeShiftedByLaterPatch()
        {
            var patches = PatchList.Create(Patch.Compute(Hello, HelloBrave).Concat(Patch.Compute(HelloBrave, "Oh, " + HelloBrave)));
            var result = patches.Apply(Hello);
            await Assert.That(result.Text).IsEqualTo("Oh, Hello brave world.");
            await Assert.That(result.Patches[0].ResultStart).IsEqualTo(4);
            await Assert.That(result.Patches[0].ResultLength).IsEqualTo(18);
            await Assert.That(result.Patches[1].ResultStart).IsEqualTo(0);
        }

        [Test]
        public async Task RepeatedApplicationGivesEqualResults()
        {
            var patches = Patch.Compute(Fox, FoxChanged);
            const string target = "The quick red rabbit jumps over the tired tiger.";
            var first = patches.Apply(target);
            var second = patches.Apply(target);
            await Assert.That(second).IsEqualTo(first);
            await Assert.That(first == second).IsTrue();
            await Assert.That(second.GetHashCode()).IsEqualTo(first.GetHashCode());
            await Assert.That(second.Patches[0]).IsEqualTo(first.Patches[0]);
        }

        [Test]
        public void InvalidThresholdThrows()
        {
            var patches = Patch.Compute(Fox, FoxChanged);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => patches.Apply(Fox, new MatchSettings(1.5f, 1000)));
        }
    }
}
