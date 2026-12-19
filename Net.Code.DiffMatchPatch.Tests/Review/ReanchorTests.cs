#nullable enable

using System;
using System.Linq;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

using static Net.Code.DiffMatchPatch.Tests.Review.AnchoringTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ReanchorTests
{
    [Fact]
    public void RepairLoop()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser"));
        var e1 = Assert.Single(p.UnanchoredEdits).Edit;

        var repaired = p.Reanchor([e1 with { After = " shall" }]);

        Assert.Empty(repaired.UnanchoredEdits);
        var change = Assert.Single(repaired.Changes);
        Assert.Equal((4, "e1"), (change.Start, change.Origin!.EditId));
        Assert.Equal("", repaired.AnchorReport.ToFeedback());
        Assert.Single(p.UnanchoredEdits);
    }

    [Fact]
    public void UnknownIdThrows()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"), new AgentEdit("i1", "Buyer", "Purchaser"));

        Assert.Throws<ArgumentException>(() => p.Reanchor([new AgentEdit("i1", "Buyer", "Purchaser") { Id = "e9" }]));
        Assert.Throws<ArgumentException>(() => p.Reanchor([new AgentEdit("i2", "30 days", "60 days") { Id = "e1" }]));
        Assert.Throws<ArgumentException>(() => p.Reanchor([new AgentEdit("i1", "Buyer", "Purchaser")]));
        Assert.Throws<ArgumentException>(() => p.Reanchor([p.UnanchoredEdits[0].Edit, p.UnanchoredEdits[0].Edit]));
        Assert.Throws<ArgumentException>(() => p.Reanchor([null!]));
        Assert.Throws<ArgumentNullException>(() => p.Reanchor(null!));
    }

    [Fact]
    public void ACorrectedEditThatStillFailsStaysUnanchored()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser"));

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "Seller" }]);

        var unanchored = Assert.Single(q.UnanchoredEdits);
        Assert.Equal(("e1", "Seller", UnanchoredReason.NotFound), (unanchored.Edit.Id, unanchored.Edit.Find, unanchored.Reason));
        Assert.Empty(q.Changes);
    }

    [Fact]
    public void DecisionsAndIdsAreKept()
    {
        var p = Anchor(
            new AgentEdit("i2", "30 days", "45 days"),
            new AgentEdit("i1", "Buyer", "Purchaser"),
            new AgentEdit("i1", "terminate", "end") { Before = "may not " })
            .AcceptIntent("i2");

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Occurrence = Occurrence.All }]);

        Assert.Equal([("c2", 4, ChangeState.Pending), ("c1", 27, ChangeState.Accepted), ("c3", 40, ChangeState.Pending)],
            q.Changes.Select(c => (c.Id, c.Start, c.State)));
        Assert.Equal(["e3"], q.UnanchoredEdits.Select(u => u.Edit.Id));
        Assert.Equal(p.Id, q.Id);
    }

    [Fact]
    public void ACorrectedEditMayOverlapAnAnchoredChange()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"), new AgentEdit("i1", "Buyer", "Purchaser"));

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "within 30", Replace = "within 60" }]);

        var unanchored = Assert.Single(q.UnanchoredEdits);
        Assert.Equal((UnanchoredReason.Overlaps, "c1"), (unanchored.Reason, unanchored.OverlapsChangeId));
    }

    [Fact]
    public void ReanchorUsesTheProposalsOptions()
    {
        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true, MatchThreshold = 0.25 }, new AgentEdit("i1", "Buyer", "Purchaser"));

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "Buyer shal" }]);

        Assert.Equal(AnchorMethod.Exact, Assert.Single(q.Changes).Origin!.Method);
        var r = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "Buyer shalt" }]);
        Assert.Equal(AnchorMethod.Fuzzy, Assert.Single(r.Changes).Origin!.Method);
    }
}
