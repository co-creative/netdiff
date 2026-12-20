#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Net.Code.DiffMatchPatch.Tests
{
    /// <summary>Properties of three-way merge over generated texts.</summary>
    public class MergePropertyTests
    {
        const int Iterations = 300;

        static IEnumerable<(string Base, string Ours, string Theirs, MergeOptions Options)> Cases(int seed)
        {
            var rnd = new Random(seed);
            for (var i = 0; i < Iterations; i++)
            {
                var b = ChangeSetPropertyTests.RandomText(rnd, rnd.Next(30));
                var ours = ChangeSetPropertyTests.RandomChangeSet(rnd, b.Length).Apply(b);
                var theirs = ChangeSetPropertyTests.RandomChangeSet(rnd, b.Length).Apply(b);
                var options = new MergeOptions
                {
                    Granularity = (DiffGranularity)rnd.Next(3),
                    AdjacentChangesConflict = rnd.Next(2) == 0,
                };
                yield return (b, ours, theirs, options);
            }
        }

        [Fact]
        public void RegionsCoverTheBase()
        {
            foreach (var (b, ours, theirs, options) in Cases(1))
            {
                var result = Merge.Compute(b, ours, theirs, options);
                int baseStart = 0, oursStart = 0, theirsStart = 0;
                MergeRegion? previous = null;
                foreach (var region in result.Regions)
                {
                    Assert.Equal(baseStart, region.BaseStart);
                    Assert.Equal(region.BaseText.Length, region.BaseLength);
                    Assert.Equal(oursStart, region.OursStart);
                    Assert.Equal(theirsStart, region.TheirsStart);
                    Assert.Equal(ours.Substring(oursStart, region.OursText.Length), region.OursText);
                    Assert.Equal(theirs.Substring(theirsStart, region.TheirsText.Length), region.TheirsText);
                    AssertConsistentKind(region);
                    if (previous is not null && region.Kind != MergeRegionKind.Conflict)
                        Assert.NotEqual(previous.Kind, region.Kind);
                    baseStart += region.BaseLength;
                    oursStart += region.OursText.Length;
                    theirsStart += region.TheirsText.Length;
                    previous = region;
                }
                Assert.Equal(b, string.Concat(result.Regions.Select(r => r.BaseText)));
                Assert.Equal(ours.Length, oursStart);
                Assert.Equal(theirs.Length, theirsStart);
                Assert.Equal(result.Ours.Apply(b), ours);
                Assert.Equal(result.Theirs.Apply(b), theirs);
            }
        }

        static void AssertConsistentKind(MergeRegion region)
        {
            switch (region.Kind)
            {
                case MergeRegionKind.Unchanged:
                    Assert.Equal(region.BaseText, region.OursText);
                    Assert.Equal(region.BaseText, region.TheirsText);
                    break;
                case MergeRegionKind.Ours:
                    Assert.NotEqual(region.BaseText, region.OursText);
                    Assert.Equal(region.BaseText, region.TheirsText);
                    break;
                case MergeRegionKind.Theirs:
                    Assert.Equal(region.BaseText, region.OursText);
                    Assert.NotEqual(region.BaseText, region.TheirsText);
                    break;
                case MergeRegionKind.Both:
                    Assert.Equal(region.OursText, region.TheirsText);
                    break;
                case MergeRegionKind.Conflict:
                    Assert.NotEqual(region.OursText, region.TheirsText);
                    break;
                default:
                    Assert.Fail($"Unexpected kind {region.Kind}.");
                    break;
            }
        }

        [Fact]
        public void OneSideUnchangedGivesTheOther()
        {
            foreach (var (b, _, theirs, options) in Cases(2))
            {
                Assert.True(Merge.Compute(b, b, theirs, options).TryGetText(out var text));
                Assert.Equal(theirs, text);
            }
        }

        [Fact]
        public void BothSidesEqualGivesThatText()
        {
            foreach (var (b, x, _, options) in Cases(3))
            {
                Assert.True(Merge.Compute(b, x, x, options).TryGetText(out var text));
                Assert.Equal(x, text);
            }
        }

        [Fact]
        public void SwappingSidesSwapsRegions()
        {
            foreach (var (b, ours, theirs, options) in Cases(4))
            {
                var result = Merge.Compute(b, ours, theirs, options);
                var swapped = Merge.Compute(b, theirs, ours, options);

                Assert.Equal(result.Regions.Select(Swap), swapped.Regions);
                Assert.Equal(result.Ours, swapped.Theirs);
                Assert.Equal(result.Theirs, swapped.Ours);
            }

            static MergeRegion Swap(MergeRegion r) => new(
                r.Kind switch { MergeRegionKind.Ours => MergeRegionKind.Theirs, MergeRegionKind.Theirs => MergeRegionKind.Ours, var k => k },
                r.BaseStart, r.BaseText, r.TheirsText, r.OursText, r.TheirsStart, r.OursStart);
        }

        [Fact]
        public void ResolvingToOursWhenTheirsEqualsBaseGivesOurs()
        {
            foreach (var (b, ours, _, options) in Cases(5))
                Assert.Equal(ours, Merge.Compute(b, ours, b, options).Resolve(r => r.OursText));
        }

        [Fact]
        public void ResolveAgreesWithTryGetText()
        {
            foreach (var (b, ours, theirs, options) in Cases(6))
            {
                var result = Merge.Compute(b, ours, theirs, options);
                if (result.TryGetText(out var text))
                    Assert.Equal(text, result.Resolve(_ => throw new InvalidOperationException()));
                Assert.Equal(result.HasConflicts, text is null);
            }
        }

        [Fact]
        public void AgreesWithMapThrough()
        {
            foreach (var (b, ours, theirs, options) in Cases(7))
            {
                var result = Merge.Compute(b, ours, theirs, options);
                var mappings = result.Ours.MapThrough(result.Theirs,
                    new MapThroughOptions { BaseText = b, AdjacentEditsConflict = options.AdjacentChangesConflict });

                var delta = 0;
                foreach (var mapping in mappings)
                {
                    var edit = mapping.Edit;
                    var oursStart = edit.Start + delta;
                    delta += edit.NewText.Length - edit.Length;

                    // The region an edit is part of contains it in the base and in ours; that region is unique.
                    var region = Assert.Single(result.Regions, r =>
                        r.BaseStart <= edit.Start && edit.End <= r.BaseStart + r.BaseLength
                        && r.OursStart <= oursStart && oursStart + edit.NewText.Length <= r.OursStart + r.OursText.Length
                        && r.Kind is MergeRegionKind.Ours or MergeRegionKind.Both or MergeRegionKind.Conflict);

                    Assert.Equal(mapping.Outcome == EditMappingOutcome.Conflict, region.Kind == MergeRegionKind.Conflict);
                    Assert.Equal(mapping.Outcome == EditMappingOutcome.AlreadyApplied, region.Kind == MergeRegionKind.Both);
                }
            }
        }
    }
}
