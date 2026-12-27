#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class RebaseTests
{
    private static Proposal P => ProposalTests.Example(new ProposalOptions { Id = "p" });

    private static (ChangeRebaseOutcome, int, int, ChangeState) Outcome(RebaseResult result, string id)
    {
        var change = result.Proposal.GetChange(id);
        return (result.Changes.Single(c => c.ChangeId == id).Outcome, change.Start, change.Length, change.State);
    }

    [Test]
    public async Task AChangeThatMoves()
    {
        var result = P.Accept("c1").Rebase("Today, The Buyer shall pay within 30 days.");

        await Assert.That(Outcome(result, "c1")).IsEqualTo((ChangeRebaseOutcome.Mapped, 11, 5, ChangeState.Accepted));
        await Assert.That(Outcome(result, "c2")).IsEqualTo((ChangeRebaseOutcome.Mapped, 34, 2, ChangeState.Pending));
        await Assert.That(result.Proposal.Apply()).IsEqualTo("Today, The Purchaser shall pay within 30 days.");
        await Assert.That(result.Proposal.Base).IsEqualTo("Today, The Buyer shall pay within 30 days.");
        await Assert.That(result.Proposal.Id).IsEqualTo("p");
        await Assert.That(result.Proposal.Intents).IsEquivalentTo(P.Intents.AsEnumerable(), CollectionOrdering.Matching);
    }

    [Test]
    public async Task DecisionMetadataIsKept()
    {
        var metadata = new DecisionMetadata("reviewer");
        var result = P.Accept("c1", metadata).Modify("c2", "60").Rebase("Today, The Buyer shall pay within 30 days.");

        await Assert.That(result.Proposal.GetChange("c1").Decision).IsEqualTo(metadata);
        await Assert.That((result.Proposal.GetChange("c2").NewText, result.Proposal.GetChange("c2").ProposedText)).IsEqualTo(("60", "45"));
    }

    [Test]
    public async Task ThePersonMadeTheSameEdit()
    {
        var result = P.Rebase("The Buyer shall pay within 45 days.");

        await Assert.That(Outcome(result, "c2").Item1).IsEqualTo(ChangeRebaseOutcome.AlreadyApplied);
        await Assert.That(result.Proposal.GetChange("c2").State).IsEqualTo(ChangeState.AlreadyApplied);
        await Assert.That(result.Proposal.Preview()).IsEqualTo("The Purchaser shall pay within 45 days.");
    }

    [Test]
    public async Task AnAcceptedChangeTheBaseAlreadyMakesIsAlreadyApplied()
    {
        var result = P.Accept("c1").Rebase("The Purchaser shall pay within 30 days.");

        await Assert.That(result.Proposal.GetChange("c1").State).IsEqualTo(ChangeState.AlreadyApplied);
        await Assert.That(result.Proposal.Apply()).IsEqualTo("The Purchaser shall pay within 30 days.");
    }

    [Test]
    public async Task TheSameResultThroughADifferentEdit()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [ProposalTests.I2], [ProposalTests.C2 with { NewText = "35" }]);

        var result = p.Rebase("The Buyer shall pay within 35 days.");

        await Assert.That((await Assert.That(result.Changes).HasSingleItem()).Outcome).IsEqualTo(ChangeRebaseOutcome.AlreadyApplied);
    }

    [Test]
    public async Task ThePersonEditedInsideAChange()
    {
        var result = P.Rebase("The Buyer shall pay within 60 days.");

        await Assert.That(Outcome(result, "c2").Item1).IsEqualTo(ChangeRebaseOutcome.Stale);
        var c2 = result.Proposal.GetChange("c2");
        await Assert.That(c2.State).IsEqualTo(ChangeState.Stale);
        await Assert.That(c2.StaleRange).IsEqualTo(new TextRange(27, 2));
        await Assert.That(result.Proposal.Preview()).IsEqualTo("The Purchaser shall pay within 60 days.");
    }

    [Test]
    public async Task AStaleChangeCanOnlyBeRejected()
    {
        var p = P.Rebase("The Buyer shall pay within 60 days.").Proposal;

        await Assert.That(p.CanAccept("c2", out _)).IsFalse();
        await Assert.That(p.CanModify("c2", out _)).IsFalse();
        var rejected = p.Reject("c2");
        await Assert.That(rejected.GetChange("c2").State).IsEqualTo(ChangeState.Rejected);
        await Assert.That(rejected.CanReopen("c2", out var reason)).IsFalse();
        await Assert.That(reason).Contains("stale");
        await Assert.That(rejected.CanAccept("c2", out _)).IsFalse();
    }

    [Test]
    public async Task StaleChangesTakeNoPartInOverlapChecks()
    {
        var p = Proposal.FromChanges(
            "abcdef",
            [new Intent("i", "x") { Cohesion = Cohesion.Divisible }],
            [new ProposedChange("a", "i", 1, 1, "B"), new ProposedChange("b", "i", 3, 1, "D")]);

        var result = p.Rebase("aXf");

        foreach (var c in result.Changes)
            await Assert.That(c.Outcome).IsEqualTo(ChangeRebaseOutcome.Stale);
        await Assert.That(result.Proposal.Preview()).IsEqualTo("aXf");
    }

    [Test]
    public void AChangeSetThatDoesNotMatch()
    {
        var changes = ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(0, 3, "A")]);

        Assert.ThrowsExactly<ArgumentException>(() => P.Rebase("The Buyer shall pay within 60 days.", changes));
        Assert.ThrowsExactly<ArgumentException>(() => P.Rebase("x", ChangeSet.Empty(1)));
    }

    [Test]
    public async Task AChangeSetFromTheEditor()
    {
        var changes = ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(0, 0, "Today, ")]);

        var result = P.Rebase("Today, The Buyer shall pay within 30 days.", changes);

        await Assert.That(Outcome(result, "c1")).IsEqualTo((ChangeRebaseOutcome.Mapped, 11, 5, ChangeState.Pending));
    }

    [Test]
    public async Task AdjacentEditsDoNotConflictByDefault()
    {
        // The person replaces "within " right up to c2's range (27, 2).
        var changes = ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(20, 7, "before ")]);

        await Assert.That(P.Rebase("The Buyer shall pay before 30 days.", changes).Changes[1].Outcome).IsEqualTo(ChangeRebaseOutcome.Mapped);
        await Assert.That(P.Rebase("The Buyer shall pay before 30 days.", ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(20, 7, "before ")]), new RebaseOptions { AdjacentEditsConflict = true }).Changes[1].Outcome).IsEqualTo(ChangeRebaseOutcome.Stale);
    }

    [Test]
    public async Task InsertionsFollowTheirAssociation()
    {
        var p = Proposal.FromChanges("ab", [], [
            new ProposedChange("before", null, 1, 0, "X") { Association = Association.Before },
        ]);
        var q = Proposal.FromChanges("ab", [], [
            new ProposedChange("after", null, 1, 0, "X") { Association = Association.After },
        ]);
        var changes = ChangeSet.Create(2, [new TextEdit(1, 1, "B")]);

        await Assert.That(p.Rebase("aB", changes).Proposal.Preview()).IsEqualTo("aXB");
        await Assert.That(p.Rebase("aB", changes).Changes[0].Outcome).IsEqualTo(ChangeRebaseOutcome.Mapped);
        await Assert.That(q.Rebase("aB", changes).Proposal.Preview()).IsEqualTo("aBX");
    }

    [Test]
    public async Task ASentenceThePersonMoved()
    {
        const string baseText = "Payment: 30 days. Delivery: 10 days.";
        var p = Proposal.FromEdits(baseText, [new Intent("i1", "Longer payment")], [new AgentEdit("i1", "Payment: 30", "Payment: 45")], null, new ProposalOptions { Id = "p" });
        await Assert.That((p.Changes[0].Start, p.Changes[0].Length)).IsEqualTo((9, 2));
        p = p.AcceptIntent("i1");
        var moved = ChangeSet.Create(baseText.Length, [new TextEdit(0, 18, ""), new TextEdit(36, 0, " Payment: 30 days.")]);
        var newBase = moved.Apply(baseText);

        var result = p.Rebase(newBase, moved);

        var outcome = await Assert.That(result.Changes).HasSingleItem();
        await Assert.That((outcome.Outcome, outcome.Method)).IsEqualTo((ChangeRebaseOutcome.Reanchored, AnchorMethod.Exact));
        var change = result.Proposal.GetChange(outcome.ChangeId);
        await Assert.That((change.Start, change.Length, change.State)).IsEqualTo((28, 2, ChangeState.Pending));
        await Assert.That((change.Origin!.MatchStart, change.Origin.MatchLength)).IsEqualTo((19, 11));
        await Assert.That(result.Proposal.Preview()).IsEqualTo("Delivery: 10 days. Payment: 45 days.");

        var off = p.Rebase(newBase, moved, new RebaseOptions { Reanchor = false });
        await Assert.That((await Assert.That(off.Changes).HasSingleItem()).Outcome).IsEqualTo(ChangeRebaseOutcome.Stale);
    }

    [Test]
    public async Task ReanchoringNeedsExactlyOnePlace()
    {
        const string baseText = "Pay 30. Pay 30.";
        var p = Proposal.FromEdits(baseText, [new Intent("i1", "x")], [new AgentEdit("i1", "30", "45") { Before = "Pay ", Occurrence = Occurrence.Nth(1) }]);

        var result = p.Rebase("Pay 31. Pay 30. Pay 30.", ChangeSet.Create(baseText.Length, [new TextEdit(4, 2, "31. Pay 30")]));

        await Assert.That((await Assert.That(result.Changes).HasSingleItem()).Outcome).IsEqualTo(ChangeRebaseOutcome.Stale);
    }

    [Test]
    public async Task RebaseOntoTheSameText()
    {
        var p = P.Accept("c1").WithBrief(Brief.Empty with { Scope = [new TextRange(0, 35)] });

        var result = p.Rebase(p.Base);

        foreach (var c in result.Changes)
            await Assert.That(c.Outcome).IsEqualTo(ChangeRebaseOutcome.Mapped);
        await Assert.That(result.Proposal).IsEqualTo(p);
        await Assert.That(result.RemovedBriefRanges).IsEmpty();
    }

    [Test]
    public async Task RebaseOfAnAgentProposalOntoTheSameTextIsEqual()
    {
        var p = AnchoringTests.Anchor(new AgentEdit("i1", "Buyer", "Purchaser"), new AgentEdit("i2", "30 days", "45 days"));

        await Assert.That(p.Rebase(p.Base).Proposal).IsEqualTo(p);
    }

    [Test]
    public async Task Cancellation()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Assert.That(() => P.Rebase("The Buyer shall pay within 60 days.", null, cancelled.Token)).Throws<OperationCanceledException>();
    }

    [Test]
    public void ArgumentsAreValidated()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => P.Rebase(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => P.Rebase("x", (ChangeSet)null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new RebaseOptions { Granularity = (DiffGranularity)9 });
    }

    [Test]
    public async Task BriefRangesMove()
    {
        var p = P.WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] });

        var result = p.Rebase("Today, The Buyer shall pay within 30 days.");

        await Assert.That(result.Proposal.Brief.Scope.AsEnumerable()).IsEquivalentTo([new TextRange(27, 14)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AModifiedBriefRangeGrows()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(20, 14)] });

        var result = p.Rebase("The Buyer shall pay within 120 days.", ChangeSet.Create(35, [new TextEdit(27, 2, "120")]));

        await Assert.That(result.Proposal.Brief.Protect.AsEnumerable()).IsEquivalentTo([new TextRange(20, 15)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ADeletedBriefRangeIsRemovedAndReported()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5), new TextRange(27, 2)] });

        var result = p.Rebase("The  shall pay within 30 days.", ChangeSet.Create(35, [new TextEdit(4, 5, "")]));

        await Assert.That(result.Proposal.Brief.Protect.AsEnumerable()).IsEquivalentTo([new TextRange(22, 2)], CollectionOrdering.Matching);
        await Assert.That(result.RemovedBriefRanges.AsEnumerable()).IsEquivalentTo([new TextRange(4, 5)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task IntentRegionsMove()
    {
        var p = Proposal.FromChanges(
            ProposalTests.Base,
            [ProposalTests.I1, ProposalTests.I2 with { Within = [new RegionAnchor("within 30 days")] }],
            [ProposalTests.C1, ProposalTests.C2]);

        var result = p.Rebase("Today, The Buyer shall pay within 30 days.");

        await Assert.That(result.Proposal.GetIntentRegions("i2").AsEnumerable()).IsEquivalentTo([new TextRange(27, 14)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task UnanchoredEditsRetry()
    {
        var p = Proposal.FromEdits(ProposalTests.Base, [ProposalTests.I1], [new AgentEdit("i1", "Seller", "Purchaser")], null, new ProposalOptions { Id = "p" });
        await Assert.That(p.UnanchoredEdits).HasSingleItem();

        var result = p.Rebase("The Seller shall pay within 30 days.");

        await Assert.That(result.Proposal.UnanchoredEdits).IsEmpty();
        var change = await Assert.That(result.Proposal.Changes).HasSingleItem();
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((4, 6, "Purchaser"));
    }

    [Test]
    public async Task UnanchoredRegionsRetry()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [ProposalTests.I1 with { Within = [new RegionAnchor("Seller")] }], []);
        await Assert.That(p.UnanchoredRegions).HasSingleItem();

        var result = p.Rebase("The Seller shall pay within 30 days.");

        await Assert.That(result.Proposal.UnanchoredRegions).IsEmpty();
        await Assert.That(result.Proposal.GetIntentRegions("i1").AsEnumerable()).IsEquivalentTo([new TextRange(4, 6)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ExternalOriginOnAttributedBase()
    {
        var a = P.Accept("c1").Render(PendingPolicy.AsBase);
        var q = Proposal.FromChanges(a, [ProposalTests.I2], [new ProposedChange("k1", "i2", 31, 2, "60")], new ProposalOptions { Id = "q" });

        var rendered = q.Rebase("Today, " + a.Text).Proposal.Render(PendingPolicy.AsProposed);

        await Assert.That(rendered.Text).IsEqualTo("Today, The Purchaser shall pay within 60 days.");
        await Assert.That(rendered.Spans[0]).IsEqualTo(new AttributedSpan(0, 7, new ExternalOrigin()));
        var purchaser = rendered.Spans.Single(s => s.Start == 11);
        await Assert.That((purchaser.Length, purchaser.Origin)).IsEqualTo((9, new ChangeOrigin("p", "c1", "i1", ChangeState.Accepted, null)));
        await Assert.That(rendered.Spans.Single(s => s.Start == 38).Origin).IsEqualTo(new ChangeOrigin("q", "k1", "i2", ChangeState.Pending, null));
    }

    [Test]
    public async Task APlainBaseStaysPlain()
    {
        var result = P.Rebase("Today, The Buyer shall pay within 30 days.");

        var span = await Assert.That(result.Proposal.Render(PendingPolicy.AsBase).Spans).HasSingleItem();
        await Assert.That(span.Origin).IsEqualTo(new BaseOrigin(0));
    }
}
