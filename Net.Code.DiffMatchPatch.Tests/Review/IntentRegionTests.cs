#nullable enable

using System;
using System.Linq;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class IntentRegionTests
{
    // "Buyer" at 4 and 40, "within 30 days" at 20.
    private const string Base = AnchoringTests.Base;

    private static Intent I1 => AnchoringTests.I1;

    private static Intent I2Within(params RegionAnchor[] regions) => AnchoringTests.I2 with { Within = [.. regions] };

    private static Proposal Anchor(Intent i2, params AgentEdit[] edits)
        => Proposal.FromEdits(Base, [I1, i2], edits, null, new ProposalOptions { Id = "p" });

    [Fact]
    public void AChangeInsideItsIntentsRegion()
    {
        var p = Anchor(I2Within(new RegionAnchor("within 30 days")), new AgentEdit("i2", "30 days", "45 days"));

        Assert.Equal([new TextRange(20, 14)], p.GetIntentRegions("i2").AsEnumerable());
        Assert.Empty(p.UnanchoredRegions);
    }

    [Fact]
    public void AnIntentWithoutWithinClaimsNoRegions()
    {
        var p = Anchor(AnchoringTests.I2, new AgentEdit("i2", "30 days", "45 days"));

        Assert.Empty(p.GetIntentRegions("i2").AsEnumerable());
        Assert.Empty(p.GetIntentRegions("i1"));
        Assert.Empty(p.UnanchoredRegions);
    }

    [Fact]
    public void ARegionThatDoesNotAnchorClaimsNothing()
    {
        var p = Anchor(I2Within(new RegionAnchor("Section 4")), new AgentEdit("i2", "30 days", "45 days"));

        Assert.Empty(p.GetIntentRegions("i2").AsEnumerable());
        var unanchored = Assert.Single(p.UnanchoredRegions);
        Assert.Equal("i2", unanchored.IntentId);
        Assert.Equal("Section 4", unanchored.Region.Find);
        Assert.Equal(UnanchoredReason.NotFound, unanchored.Reason);
        Assert.Single(p.Changes);
    }

    [Fact]
    public void AnAmbiguousRegionDoesNotAnchor()
    {
        var p = Anchor(I2Within(new RegionAnchor("Buyer")));

        var unanchored = Assert.Single(p.UnanchoredRegions);
        Assert.Equal(UnanchoredReason.Ambiguous, unanchored.Reason);
        Assert.Equal([4, 40], unanchored.Candidates.Select(c => c.Start));
    }

    [Fact]
    public void RegionsUseContextOccurrenceAndTheLadder()
    {
        var p = Anchor(I2Within(
            new RegionAnchor("Buyer") { Occurrence = Occurrence.All },
            new RegionAnchor("pay") { Before = "shall ", After = " within" },
            new RegionAnchor("may  terminate.")));

        Assert.Equal(
            [new TextRange(4, 5), new TextRange(16, 3), new TextRange(40, 5), new TextRange(46, 14)],
            p.GetIntentRegions("i2").AsEnumerable());
    }

    [Fact]
    public void RegionsOfProposalsFromChangesAreAnchoredToo()
    {
        var p = Proposal.FromChanges(
            ProposalTests.Base,
            [ProposalTests.I1, ProposalTests.I2 with { Within = [new RegionAnchor("within 30 days")] }],
            [ProposalTests.C1, ProposalTests.C2]);

        Assert.Equal([new TextRange(20, 14)], p.GetIntentRegions("i2").AsEnumerable());
    }

    [Fact]
    public void RegionsSurviveDecisions()
    {
        var p = Anchor(I2Within(new RegionAnchor("within 30 days")), new AgentEdit("i2", "30 days", "45 days"));

        var accepted = p.AcceptIntent("i2");

        Assert.Equal([new TextRange(20, 14)], accepted.GetIntentRegions("i2").AsEnumerable());
        Assert.Equal(p.UnanchoredRegions.AsEnumerable(), accepted.UnanchoredRegions);
    }

    [Fact]
    public void GetIntentRegionsOfAnUnknownIntentThrows()
    {
        var p = Anchor(AnchoringTests.I2);

        Assert.Throws<ArgumentException>(() => p.GetIntentRegions("x"));
        Assert.Throws<ArgumentNullException>(() => p.GetIntentRegions(null!));
    }

    [Fact]
    public void RegionAnchorsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => new RegionAnchor(null!));
        Assert.Throws<ArgumentException>(() => new RegionAnchor(""));
        Assert.Throws<ArgumentException>(() => new RegionAnchor("x") with { Find = "" });
    }

    [Fact]
    public void IntentsWithTheSameRegionsAreEqual()
    {
        Assert.Equal(I2Within(new RegionAnchor("a")), I2Within(new RegionAnchor("a")));
        Assert.NotEqual(I2Within(new RegionAnchor("a")), I2Within(new RegionAnchor("b")));
        Assert.NotEqual(I2Within(new RegionAnchor("a")), AnchoringTests.I2);
    }

    [Fact]
    public void TextRangeIsValidated()
    {
        Assert.Equal(34, new TextRange(20, 14).End);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextRange(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextRange(1, -1));
    }
}
