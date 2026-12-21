#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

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

        [Test]
        public async Task RegionsCoverTheBase()
        {
            foreach (var (b, ours, theirs, options) in Cases(1))
            {
                var result = Merge.Compute(b, ours, theirs, options);
                int baseStart = 0, oursStart = 0, theirsStart = 0;
                MergeRegion? previous = null;
                foreach (var region in result.Regions)
                {
                    await Assert.That(region.BaseStart).IsEqualTo(baseStart);
                    await Assert.That(region.BaseLength).IsEqualTo(region.BaseText.Length);
                    await Assert.That(region.OursStart).IsEqualTo(oursStart);
                    await Assert.That(region.TheirsStart).IsEqualTo(theirsStart);
                    await Assert.That(region.OursText).IsEqualTo(ours.Substring(oursStart, region.OursText.Length));
                    await Assert.That(region.TheirsText).IsEqualTo(theirs.Substring(theirsStart, region.TheirsText.Length));
                    await AssertConsistentKind(region);
                    if (previous is not null && region.Kind != MergeRegionKind.Conflict)
                        await Assert.That(region.Kind).IsNotEqualTo(previous.Kind);
                    baseStart += region.BaseLength;
                    oursStart += region.OursText.Length;
                    theirsStart += region.TheirsText.Length;
                    previous = region;
                }
                await Assert.That(string.Concat(result.Regions.Select(r => r.BaseText))).IsEqualTo(b);
                await Assert.That(oursStart).IsEqualTo(ours.Length);
                await Assert.That(theirsStart).IsEqualTo(theirs.Length);
                await Assert.That(ours).IsEqualTo(result.Ours.Apply(b));
                await Assert.That(theirs).IsEqualTo(result.Theirs.Apply(b));
            }
        }

        static async Task AssertConsistentKind(MergeRegion region)
        {
            switch (region.Kind)
            {
                case MergeRegionKind.Unchanged:
                    await Assert.That(region.OursText).IsEqualTo(region.BaseText);
                    await Assert.That(region.TheirsText).IsEqualTo(region.BaseText);
                    break;
                case MergeRegionKind.Ours:
                    await Assert.That(region.OursText).IsNotEqualTo(region.BaseText);
                    await Assert.That(region.TheirsText).IsEqualTo(region.BaseText);
                    break;
                case MergeRegionKind.Theirs:
                    await Assert.That(region.OursText).IsEqualTo(region.BaseText);
                    await Assert.That(region.TheirsText).IsNotEqualTo(region.BaseText);
                    break;
                case MergeRegionKind.Both:
                    await Assert.That(region.TheirsText).IsEqualTo(region.OursText);
                    break;
                case MergeRegionKind.Conflict:
                    await Assert.That(region.TheirsText).IsNotEqualTo(region.OursText);
                    break;
                default:
                    Assert.Fail($"Unexpected kind {region.Kind}.");
                    break;
            }
        }

        [Test]
        public async Task OneSideUnchangedGivesTheOther()
        {
            foreach (var (b, _, theirs, options) in Cases(2))
            {
                await Assert.That(Merge.Compute(b, b, theirs, options).TryGetText(out var text)).IsTrue();
                await Assert.That(text).IsEqualTo(theirs);
            }
        }

        [Test]
        public async Task BothSidesEqualGivesThatText()
        {
            foreach (var (b, x, _, options) in Cases(3))
            {
                await Assert.That(Merge.Compute(b, x, x, options).TryGetText(out var text)).IsTrue();
                await Assert.That(text).IsEqualTo(x);
            }
        }

        [Test]
        public async Task SwappingSidesSwapsRegions()
        {
            foreach (var (b, ours, theirs, options) in Cases(4))
            {
                var result = Merge.Compute(b, ours, theirs, options);
                var swapped = Merge.Compute(b, theirs, ours, options);

                await Assert.That(swapped.Regions).IsEquivalentTo(result.Regions.Select(Swap), CollectionOrdering.Matching);
                await Assert.That(swapped.Theirs).IsEqualTo(result.Ours);
                await Assert.That(swapped.Ours).IsEqualTo(result.Theirs);
            }

            static MergeRegion Swap(MergeRegion r) => new(
                r.Kind switch { MergeRegionKind.Ours => MergeRegionKind.Theirs, MergeRegionKind.Theirs => MergeRegionKind.Ours, var k => k },
                r.BaseStart, r.BaseText, r.TheirsText, r.OursText, r.TheirsStart, r.OursStart);
        }

        [Test]
        public async Task ResolvingToOursWhenTheirsEqualsBaseGivesOurs()
        {
            foreach (var (b, ours, _, options) in Cases(5))
                await Assert.That(Merge.Compute(b, ours, b, options).Resolve(r => r.OursText)).IsEqualTo(ours);
        }

        [Test]
        public async Task ResolveAgreesWithTryGetText()
        {
            foreach (var (b, ours, theirs, options) in Cases(6))
            {
                var result = Merge.Compute(b, ours, theirs, options);
                if (result.TryGetText(out var text))
                    await Assert.That(result.Resolve(_ => throw new InvalidOperationException())).IsEqualTo(text);
                await Assert.That(text is null).IsEqualTo(result.HasConflicts);
            }
        }

        [Test]
        public async Task AgreesWithMapThrough()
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
                    var region = await Assert.That(result.Regions).HasSingleItem(r =>
                        r.BaseStart <= edit.Start && edit.End <= r.BaseStart + r.BaseLength
                        && r.OursStart <= oursStart && oursStart + edit.NewText.Length <= r.OursStart + r.OursText.Length
                        && r.Kind is MergeRegionKind.Ours or MergeRegionKind.Both or MergeRegionKind.Conflict);

                    await Assert.That(region.Kind == MergeRegionKind.Conflict).IsEqualTo(mapping.Outcome == EditMappingOutcome.Conflict);
                    await Assert.That(region.Kind == MergeRegionKind.Both).IsEqualTo(mapping.Outcome == EditMappingOutcome.AlreadyApplied);
                }
            }
        }
    }
}
