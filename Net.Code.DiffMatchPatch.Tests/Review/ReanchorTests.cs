#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;
using static Net.Code.DiffMatchPatch.Tests.Review.AnchoringTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ReanchorTests
{
    [Test]
    public async Task RepairLoop()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser"));
        var e1 = (await Assert.That(p.UnanchoredEdits).HasSingleItem()).Edit;

        var repaired = p.Reanchor([e1 with { After = " shall" }]);

        await Assert.That(repaired.UnanchoredEdits).IsEmpty();
        var change = await Assert.That(repaired.Changes).HasSingleItem();
        await Assert.That((change.Start, change.Origin!.EditId)).IsEqualTo((4, "e1"));
        await Assert.That(repaired.AnchorReport.ToFeedback()).IsEqualTo("");
        await Assert.That(p.UnanchoredEdits).HasSingleItem();
    }

    [Test]
    public void UnknownIdThrows()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"), new AgentEdit("i1", "Buyer", "Purchaser"));

        Assert.ThrowsExactly<ArgumentException>(() => p.Reanchor([new AgentEdit("i1", "Buyer", "Purchaser") { Id = "e9" }]));
        Assert.ThrowsExactly<ArgumentException>(() => p.Reanchor([new AgentEdit("i2", "30 days", "60 days") { Id = "e1" }]));
        Assert.ThrowsExactly<ArgumentException>(() => p.Reanchor([new AgentEdit("i1", "Buyer", "Purchaser")]));
        Assert.ThrowsExactly<ArgumentException>(() => p.Reanchor([p.UnanchoredEdits[0].Edit, p.UnanchoredEdits[0].Edit]));
        Assert.ThrowsExactly<ArgumentException>(() => p.Reanchor([null!]));
        Assert.ThrowsExactly<ArgumentNullException>(() => p.Reanchor(null!));
    }

    [Test]
    public async Task ACorrectedEditThatStillFailsStaysUnanchored()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser"));

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "Seller" }]);

        var unanchored = await Assert.That(q.UnanchoredEdits).HasSingleItem();
        await Assert.That((unanchored.Edit.Id, unanchored.Edit.Find, unanchored.Reason)).IsEqualTo(("e1", "Seller", UnanchoredReason.NotFound));
        await Assert.That(q.Changes).IsEmpty();
    }

    [Test]
    public async Task DecisionsAndIdsAreKept()
    {
        var p = Anchor(
            new AgentEdit("i2", "30 days", "45 days"),
            new AgentEdit("i1", "Buyer", "Purchaser"),
            new AgentEdit("i1", "terminate", "end") { Before = "may not " })
            .AcceptIntent("i2");

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Occurrence = Occurrence.All }]);

        await Assert.That(q.Changes.Select(c => (c.Id, c.Start, c.State))).IsEquivalentTo([("c2", 4, ChangeState.Pending), ("c1", 27, ChangeState.Accepted), ("c3", 40, ChangeState.Pending)], CollectionOrdering.Matching);
        await Assert.That(q.UnanchoredEdits.Select(u => u.Edit.Id!)).IsEquivalentTo(["e3"], CollectionOrdering.Matching);
        await Assert.That(q.Id).IsEqualTo(p.Id);
    }

    [Test]
    public async Task ACorrectedEditMayOverlapAnAnchoredChange()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"), new AgentEdit("i1", "Buyer", "Purchaser"));

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "within 30", Replace = "within 60" }]);

        var unanchored = await Assert.That(q.UnanchoredEdits).HasSingleItem();
        await Assert.That((unanchored.Reason, unanchored.OverlapsChangeId)).IsEqualTo((UnanchoredReason.Overlaps, "c1"));
    }

    [Test]
    public async Task ReanchorUsesTheProposalsOptions()
    {
        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true, MatchThreshold = 0.25 }, new AgentEdit("i1", "Buyer", "Purchaser"));

        var q = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "Buyer shal" }]);

        await Assert.That((await Assert.That(q.Changes).HasSingleItem()).Origin!.Method).IsEqualTo(AnchorMethod.Exact);
        var r = p.Reanchor([p.UnanchoredEdits[0].Edit with { Find = "Buyer shalt" }]);
        await Assert.That((await Assert.That(r.Changes).HasSingleItem()).Origin!.Method).IsEqualTo(AnchorMethod.Fuzzy);
    }
}
