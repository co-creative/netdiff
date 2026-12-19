using System;
using System.Linq;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    public class PatchApplyTests
    {
        const string Fox = "The quick brown fox jumps over the lazy dog.";
        const string FoxChanged = "That quick brown fox jumped over a lazy dog.";
        const string Hello = "Hello world.";
        const string HelloBrave = "Hello brave world.";

        [Fact]
        public void EmptyPatchList()
        {
            var result = PatchList.Empty.Apply("abc");
            Assert.Equal("abc", result.Text);
            Assert.Empty(result.Patches);
            Assert.True(result.AllApplied);
        }

        [Theory]
        [InlineData(Fox)]
        [InlineData("The quick red rabbit jumps over the tired tiger.")]
        [InlineData("I am the very model of a modern major general.")]
        [InlineData("")]
        public void OneOutcomePerPatch(string target)
        {
            var patches = Patch.Compute(Fox, FoxChanged);
            Assert.Equal(2, patches.Count);
            var result = patches.Apply(target);
            Assert.Equal(new[] { 0, 1 }, result.Patches.Select(p => p.PatchIndex));
        }

        [Fact]
        public void OriginalFuzzyExample()
        {
            var result = Patch.Compute(Fox, FoxChanged).Apply("The quick red rabbit jumps over the tired tiger.");
            Assert.Equal("That quick red rabbit jumped over a tired tiger.", result.Text);
            Assert.All(result.Patches, p => Assert.Equal(PatchApplyStatus.Fuzzy, p.Status));
            Assert.True(result.AllApplied);
        }

        [Fact]
        public void ExactAtExpectedLocation()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply(Hello);
            Assert.Equal(HelloBrave, result.Text);
            var outcome = Assert.Single(result.Patches);
            Assert.Equal(PatchApplyStatus.Exact, outcome.Status);
            Assert.Equal(PatchFailureReason.None, outcome.FailureReason);
            Assert.Single(outcome.Fragments);
            Assert.Equal(0, outcome.ExpectedStart);
            Assert.Equal(0, outcome.ActualStart);
            Assert.Equal(0, outcome.Drift);
            Assert.Equal(0, outcome.EditDistance);
            Assert.Equal(0.0, outcome.MatchScore);
        }

        [Fact]
        public void ExactAtShiftedLocation()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply("Preface. Hello world.");
            Assert.Equal("Preface. Hello brave world.", result.Text);
            var outcome = Assert.Single(result.Patches);
            Assert.Equal(PatchApplyStatus.Exact, outcome.Status);
            Assert.Equal(0, outcome.ExpectedStart);
            Assert.Equal(9, outcome.ActualStart);
            Assert.Equal(9, outcome.Drift);
            Assert.Equal(0, outcome.EditDistance);
            Assert.NotNull(outcome.MatchScore);
            Assert.InRange(outcome.MatchScore!.Value, double.Epsilon, MatchSettings.Default.MatchThreshold);
        }

        [Fact]
        public void PaddedPatchNearStartIsExact()
        {
            var result = Patch.Compute(Fox, FoxChanged).Apply("Preface. " + Fox);
            Assert.Equal("Preface. " + FoxChanged, result.Text);
            var first = result.Patches[0];
            Assert.Equal(PatchApplyStatus.Exact, first.Status);
            Assert.Equal(0, first.ExpectedStart);
            Assert.Equal(9, first.ActualStart);
            Assert.Equal(9, first.Drift);
            Assert.Equal(0, first.EditDistance);
        }

        [Fact]
        public void SplitPatchPaddedAtBothEndsIsExact()
        {
            // One patch longer than 32 characters, padded at both ends, is split into fragments whose context
            // includes padding; applied 9 characters further on, every fragment is found verbatim.
            const string source = "x1234567890123456789012345678901234567890123456789012345678901234567890y";
            var patches = Patch.Compute(source, "xabcy");
            var result = patches.Apply("Preface. " + source);
            Assert.Equal("Preface. xabcy", result.Text);
            var outcome = Assert.Single(result.Patches);
            Assert.True(outcome.Fragments.Length > 1);
            Assert.All(outcome.Fragments, f =>
            {
                Assert.Equal(PatchApplyStatus.Exact, f.Status);
                Assert.Equal(0, f.EditDistance);
            });
            // Later fragments are expected where the drift of the earlier ones puts them.
            Assert.Equal(9, outcome.Fragments[0].Drift);
            Assert.All(outcome.Fragments.Skip(1), f => Assert.Equal(0, f.Drift));
            Assert.Equal(PatchApplyStatus.Exact, outcome.Status);
            Assert.Equal(0, outcome.ExpectedStart);
            Assert.Equal(9, outcome.ActualStart);
            Assert.Equal(9, outcome.ResultStart);
            Assert.Equal(5, outcome.ResultLength);
        }

        [Fact]
        public void PaddedPatchOneCharacterLaterIsExact()
        {
            var result = Patch.Compute(Fox, FoxChanged).Apply("X" + Fox);
            Assert.Equal("X" + FoxChanged, result.Text);
            var first = result.Patches[0];
            Assert.Equal(PatchApplyStatus.Exact, first.Status);
            Assert.Equal(0, first.ExpectedStart);
            Assert.Equal(1, first.ActualStart);
            Assert.Equal(1, first.Drift);
            Assert.Equal(0, first.EditDistance);
        }

        [Fact]
        public void FuzzyMatch()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply("Hello wrld.");
            Assert.Equal("Hello brave wrld.", result.Text);
            var outcome = Assert.Single(result.Patches);
            Assert.Equal(PatchApplyStatus.Fuzzy, outcome.Status);
            Assert.Equal(PatchFailureReason.None, outcome.FailureReason);
            Assert.True(outcome.EditDistance > 0);
        }

        [Fact]
        public void FailedPatches()
        {
            const string target = "I am the very model of a modern major general.";
            var result = Patch.Compute(Fox, FoxChanged).Apply(target);
            Assert.Equal(target, result.Text);
            Assert.Equal(2, result.Patches.Length);
            Assert.All(result.Patches, p =>
            {
                Assert.Equal(PatchApplyStatus.Failed, p.Status);
                Assert.Equal(PatchFailureReason.NoMatch, p.FailureReason);
                Assert.Null(p.ActualStart);
                Assert.Null(p.Drift);
                Assert.Null(p.MatchScore);
                Assert.Null(p.EditDistance);
                Assert.Null(p.ResultStart);
                Assert.Null(p.ResultLength);
            });
            Assert.False(result.AllApplied);
        }

        [Fact]
        public void PartiallyAppliedLargeDeletion()
        {
            var patches = Patch.Compute("x1234567890123456789012345678901234567890123456789012345678901234567890y", "xabcy");
            var result = patches.Apply("x12345678901234567890---------------++++++++++---------------12345678901234567890y");
            Assert.Equal("xabc12345678901234567890---------------++++++++++---------------12345678901234567890y", result.Text);
            var outcome = Assert.Single(result.Patches);
            Assert.Equal(PatchApplyStatus.Partial, outcome.Status);
            Assert.Equal(2, outcome.Fragments.Length);
            Assert.Equal(PatchApplyStatus.Failed, outcome.Fragments[0].Status);
            Assert.Equal(PatchFailureReason.ContentMismatch, outcome.Fragments[0].FailureReason);
            Assert.NotEqual(PatchApplyStatus.Failed, outcome.Fragments[1].Status);
            Assert.NotEqual(PatchFailureReason.None, outcome.FailureReason);
            Assert.Equal(outcome.Fragments[0].FailureReason, outcome.FailureReason);
            Assert.False(result.AllApplied);
        }

        [Fact]
        public void ResultRangeOfShiftedPatch()
        {
            var result = Patch.Compute(Hello, HelloBrave).Apply("Preface. Hello world.");
            var outcome = Assert.Single(result.Patches);
            Assert.Equal(9, outcome.ResultStart);
            Assert.Equal(18, outcome.ResultLength);
            Assert.Equal(HelloBrave, result.Text.Substring(9, 18));
        }

        [Fact]
        public void ResultRangeShiftedByLaterPatch()
        {
            var patches = PatchList.Create(Patch.Compute(Hello, HelloBrave).Concat(Patch.Compute(HelloBrave, "Oh, " + HelloBrave)));
            var result = patches.Apply(Hello);
            Assert.Equal("Oh, Hello brave world.", result.Text);
            Assert.Equal(4, result.Patches[0].ResultStart);
            Assert.Equal(18, result.Patches[0].ResultLength);
            Assert.Equal(0, result.Patches[1].ResultStart);
        }

        [Fact]
        public void RepeatedApplicationGivesEqualResults()
        {
            var patches = Patch.Compute(Fox, FoxChanged);
            const string target = "The quick red rabbit jumps over the tired tiger.";
            var first = patches.Apply(target);
            var second = patches.Apply(target);
            Assert.Equal(first, second);
            Assert.True(first == second);
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
            Assert.Equal(first.Patches[0], second.Patches[0]);
        }

        [Fact]
        public void InvalidThresholdThrows()
        {
            var patches = Patch.Compute(Fox, FoxChanged);
            Assert.Throws<ArgumentOutOfRangeException>(() => patches.Apply(Fox, new MatchSettings(1.5f, 1000)));
        }
    }
}
