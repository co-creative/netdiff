#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class IntentRegionTests
{
    // "Buyer" at 4 and 40, "within 30 days" at 20.
    private const string Base = AnchoringTests.Base;

    private static Intent I1 => AnchoringTests.I1;

    private static Intent I2Within(params RegionAnchor[] regions) => AnchoringTests.I2 with { Within = [.. regions] };

    private static Proposal Anchor(Intent i2, params AgentEdit[] edits)
        => Proposal.FromEdits(Base, [I1, i2], edits, null, new ProposalOptions { Id = "p" });

    [Test]
    public async Task AChangeInsideItsIntentsRegion()
    {
        var p = Anchor(I2Within(new RegionAnchor("within 30 days")), new AgentEdit("i2", "30 days", "45 days"));

        await Assert.That(p.GetIntentRegions("i2").AsEnumerable()).IsEquivalentTo([new TextRange(20, 14)], CollectionOrdering.Matching);
        await Assert.That(p.UnanchoredRegions).IsEmpty();
    }

    [Test]
    public async Task AnIntentWithoutWithinClaimsNoRegions()
    {
        var p = Anchor(AnchoringTests.I2, new AgentEdit("i2", "30 days", "45 days"));

        await Assert.That(p.GetIntentRegions("i2").AsEnumerable()).IsEmpty();
        await Assert.That(p.GetIntentRegions("i1")).IsEmpty();
        await Assert.That(p.UnanchoredRegions).IsEmpty();
    }

    [Test]
    public async Task ARegionThatDoesNotAnchorClaimsNothing()
    {
        var p = Anchor(I2Within(new RegionAnchor("Section 4")), new AgentEdit("i2", "30 days", "45 days"));

        await Assert.That(p.GetIntentRegions("i2").AsEnumerable()).IsEmpty();
        var unanchored = await Assert.That(p.UnanchoredRegions).HasSingleItem();
        await Assert.That(unanchored.IntentId).IsEqualTo("i2");
        await Assert.That(unanchored.Region.Find).IsEqualTo("Section 4");
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.NotFound);
        await Assert.That(p.Changes).HasSingleItem();
    }

    [Test]
    public async Task AnAmbiguousRegionDoesNotAnchor()
    {
        var p = Anchor(I2Within(new RegionAnchor("Buyer")));

        var unanchored = await Assert.That(p.UnanchoredRegions).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.Ambiguous);
        await Assert.That(unanchored.Candidates.Select(c => c.Start)).IsEquivalentTo([4, 40], CollectionOrdering.Matching);
    }

    [Test]
    public async Task RegionsUseContextOccurrenceAndTheLadder()
    {
        var p = Anchor(I2Within(
            new RegionAnchor("Buyer") { Occurrence = Occurrence.All },
            new RegionAnchor("pay") { Before = "shall ", After = " within" },
            new RegionAnchor("may  terminate.")));

        await Assert.That(p.GetIntentRegions("i2").AsEnumerable()).IsEquivalentTo([new TextRange(4, 5), new TextRange(16, 3), new TextRange(40, 5), new TextRange(46, 14)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task RegionsOfProposalsFromChangesAreAnchoredToo()
    {
        var p = Proposal.FromChanges(
            ProposalTests.Base,
            [ProposalTests.I1, ProposalTests.I2 with { Within = [new RegionAnchor("within 30 days")] }],
            [ProposalTests.C1, ProposalTests.C2]);

        await Assert.That(p.GetIntentRegions("i2").AsEnumerable()).IsEquivalentTo([new TextRange(20, 14)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task RegionsSurviveDecisions()
    {
        var p = Anchor(I2Within(new RegionAnchor("within 30 days")), new AgentEdit("i2", "30 days", "45 days"));

        var accepted = p.AcceptIntent("i2");

        await Assert.That(accepted.GetIntentRegions("i2").AsEnumerable()).IsEquivalentTo([new TextRange(20, 14)], CollectionOrdering.Matching);
        await Assert.That(accepted.UnanchoredRegions).IsEqualTo(p.UnanchoredRegions.AsEnumerable());
    }

    [Test]
    public void GetIntentRegionsOfAnUnknownIntentThrows()
    {
        var p = Anchor(AnchoringTests.I2);

        Assert.ThrowsExactly<ArgumentException>(() => p.GetIntentRegions("x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => p.GetIntentRegions(null!));
    }

    [Test]
    public void RegionAnchorsAreValidated()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new RegionAnchor(null!));
        Assert.ThrowsExactly<ArgumentException>(() => new RegionAnchor(""));
        Assert.ThrowsExactly<ArgumentException>(() => _ = new RegionAnchor("x") with { Find = "" });
    }

    [Test]
    public async Task IntentsWithTheSameRegionsAreEqual()
    {
        await Assert.That(I2Within(new RegionAnchor("a"))).IsEqualTo(I2Within(new RegionAnchor("a")));
        await Assert.That(I2Within(new RegionAnchor("b"))).IsNotEqualTo(I2Within(new RegionAnchor("a")));
        await Assert.That(AnchoringTests.I2).IsNotEqualTo(I2Within(new RegionAnchor("a")));
    }

    [Test]
    public async Task TextRangeIsValidated()
    {
        await Assert.That(new TextRange(20, 14).End).IsEqualTo(34);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TextRange(-1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TextRange(1, -1));
    }
}
