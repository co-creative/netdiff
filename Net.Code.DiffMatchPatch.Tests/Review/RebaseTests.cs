#nullable enable

using System;
using System.Linq;
using System.Threading;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class RebaseTests
{
    private static Proposal P => ProposalTests.Example(new ProposalOptions { Id = "p" });

    private static (ChangeRebaseOutcome, int, int, ChangeState) Outcome(RebaseResult result, string id)
    {
        var change = result.Proposal.GetChange(id);
        return (result.Changes.Single(c => c.ChangeId == id).Outcome, change.Start, change.Length, change.State);
    }

    [Fact]
    public void AChangeThatMoves()
    {
        var result = P.Accept("c1").Rebase("Today, The Buyer shall pay within 30 days.");

        Assert.Equal((ChangeRebaseOutcome.Mapped, 11, 5, ChangeState.Accepted), Outcome(result, "c1"));
        Assert.Equal((ChangeRebaseOutcome.Mapped, 34, 2, ChangeState.Pending), Outcome(result, "c2"));
        Assert.Equal("Today, The Purchaser shall pay within 30 days.", result.Proposal.Apply());
        Assert.Equal("Today, The Buyer shall pay within 30 days.", result.Proposal.Base);
        Assert.Equal("p", result.Proposal.Id);
        Assert.Equal(P.Intents.AsEnumerable(), result.Proposal.Intents);
    }

    [Fact]
    public void DecisionMetadataIsKept()
    {
        var metadata = new DecisionMetadata("reviewer");
        var result = P.Accept("c1", metadata).Modify("c2", "60").Rebase("Today, The Buyer shall pay within 30 days.");

        Assert.Equal(metadata, result.Proposal.GetChange("c1").Decision);
        Assert.Equal(("60", "45"), (result.Proposal.GetChange("c2").NewText, result.Proposal.GetChange("c2").ProposedText));
    }

    [Fact]
    public void ThePersonMadeTheSameEdit()
    {
        var result = P.Rebase("The Buyer shall pay within 45 days.");

        Assert.Equal(ChangeRebaseOutcome.AlreadyApplied, Outcome(result, "c2").Item1);
        Assert.Equal(ChangeState.AlreadyApplied, result.Proposal.GetChange("c2").State);
        Assert.Equal("The Purchaser shall pay within 45 days.", result.Proposal.Preview());
    }

    [Fact]
    public void AnAcceptedChangeTheBaseAlreadyMakesIsAlreadyApplied()
    {
        var result = P.Accept("c1").Rebase("The Purchaser shall pay within 30 days.");

        Assert.Equal(ChangeState.AlreadyApplied, result.Proposal.GetChange("c1").State);
        Assert.Equal("The Purchaser shall pay within 30 days.", result.Proposal.Apply());
    }

    [Fact]
    public void TheSameResultThroughADifferentEdit()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [ProposalTests.I2], [ProposalTests.C2 with { NewText = "35" }]);

        var result = p.Rebase("The Buyer shall pay within 35 days.");

        Assert.Equal(ChangeRebaseOutcome.AlreadyApplied, Assert.Single(result.Changes).Outcome);
    }

    [Fact]
    public void ThePersonEditedInsideAChange()
    {
        var result = P.Rebase("The Buyer shall pay within 60 days.");

        Assert.Equal(ChangeRebaseOutcome.Stale, Outcome(result, "c2").Item1);
        var c2 = result.Proposal.GetChange("c2");
        Assert.Equal(ChangeState.Stale, c2.State);
        Assert.Equal(new TextRange(27, 2), c2.StaleRange);
        Assert.Equal("The Purchaser shall pay within 60 days.", result.Proposal.Preview());
    }

    [Fact]
    public void AStaleChangeCanOnlyBeRejected()
    {
        var p = P.Rebase("The Buyer shall pay within 60 days.").Proposal;

        Assert.False(p.CanAccept("c2", out _));
        Assert.False(p.CanModify("c2", out _));
        var rejected = p.Reject("c2");
        Assert.Equal(ChangeState.Rejected, rejected.GetChange("c2").State);
        Assert.False(rejected.CanReopen("c2", out var reason));
        Assert.Contains("stale", reason);
        Assert.False(rejected.CanAccept("c2", out _));
    }

    [Fact]
    public void StaleChangesTakeNoPartInOverlapChecks()
    {
        var p = Proposal.FromChanges(
            "abcdef",
            [new Intent("i", "x") { Cohesion = Cohesion.Divisible }],
            [new ProposedChange("a", "i", 1, 1, "B"), new ProposedChange("b", "i", 3, 1, "D")]);

        var result = p.Rebase("aXf");

        Assert.All(result.Changes, c => Assert.Equal(ChangeRebaseOutcome.Stale, c.Outcome));
        Assert.Equal("aXf", result.Proposal.Preview());
    }

    [Fact]
    public void AChangeSetThatDoesNotMatch()
    {
        var changes = ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(0, 3, "A")]);

        Assert.Throws<ArgumentException>(() => P.Rebase("The Buyer shall pay within 60 days.", changes));
        Assert.Throws<ArgumentException>(() => P.Rebase("x", ChangeSet.Empty(1)));
    }

    [Fact]
    public void AChangeSetFromTheEditor()
    {
        var changes = ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(0, 0, "Today, ")]);

        var result = P.Rebase("Today, The Buyer shall pay within 30 days.", changes);

        Assert.Equal((ChangeRebaseOutcome.Mapped, 11, 5, ChangeState.Pending), Outcome(result, "c1"));
    }

    [Fact]
    public void AdjacentEditsDoNotConflictByDefault()
    {
        // The person replaces "within " right up to c2's range (27, 2).
        var changes = ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(20, 7, "before ")]);

        Assert.Equal(ChangeRebaseOutcome.Mapped, P.Rebase("The Buyer shall pay before 30 days.", changes).Changes[1].Outcome);
        Assert.Equal(
            ChangeRebaseOutcome.Stale,
            P.Rebase("The Buyer shall pay before 30 days.", ChangeSet.Create(ProposalTests.Base.Length, [new TextEdit(20, 7, "before ")]), new RebaseOptions { AdjacentEditsConflict = true }).Changes[1].Outcome);
    }

    [Fact]
    public void InsertionsFollowTheirAssociation()
    {
        var p = Proposal.FromChanges("ab", [], [
            new ProposedChange("before", null, 1, 0, "X") { Association = Association.Before },
        ]);
        var q = Proposal.FromChanges("ab", [], [
            new ProposedChange("after", null, 1, 0, "X") { Association = Association.After },
        ]);
        var changes = ChangeSet.Create(2, [new TextEdit(1, 1, "B")]);

        Assert.Equal("aXB", p.Rebase("aB", changes).Proposal.Preview());
        Assert.Equal(ChangeRebaseOutcome.Mapped, p.Rebase("aB", changes).Changes[0].Outcome);
        Assert.Equal("aBX", q.Rebase("aB", changes).Proposal.Preview());
    }

    [Fact]
    public void ASentenceThePersonMoved()
    {
        const string baseText = "Payment: 30 days. Delivery: 10 days.";
        var p = Proposal.FromEdits(baseText, [new Intent("i1", "Longer payment")], [new AgentEdit("i1", "Payment: 30", "Payment: 45")], null, new ProposalOptions { Id = "p" });
        Assert.Equal((9, 2), (p.Changes[0].Start, p.Changes[0].Length));
        p = p.AcceptIntent("i1");
        var moved = ChangeSet.Create(baseText.Length, [new TextEdit(0, 18, ""), new TextEdit(36, 0, " Payment: 30 days.")]);
        var newBase = moved.Apply(baseText);

        var result = p.Rebase(newBase, moved);

        var outcome = Assert.Single(result.Changes);
        Assert.Equal((ChangeRebaseOutcome.Reanchored, AnchorMethod.Exact), (outcome.Outcome, outcome.Method));
        var change = result.Proposal.GetChange(outcome.ChangeId);
        Assert.Equal((28, 2, ChangeState.Pending), (change.Start, change.Length, change.State));
        Assert.Equal((19, 11), (change.Origin!.MatchStart, change.Origin.MatchLength));
        Assert.Equal("Delivery: 10 days. Payment: 45 days.", result.Proposal.Preview());

        var off = p.Rebase(newBase, moved, new RebaseOptions { Reanchor = false });
        Assert.Equal(ChangeRebaseOutcome.Stale, Assert.Single(off.Changes).Outcome);
    }

    [Fact]
    public void ReanchoringNeedsExactlyOnePlace()
    {
        const string baseText = "Pay 30. Pay 30.";
        var p = Proposal.FromEdits(baseText, [new Intent("i1", "x")], [new AgentEdit("i1", "30", "45") { Before = "Pay ", Occurrence = Occurrence.Nth(1) }]);

        var result = p.Rebase("Pay 31. Pay 30. Pay 30.", ChangeSet.Create(baseText.Length, [new TextEdit(4, 2, "31. Pay 30")]));

        Assert.Equal(ChangeRebaseOutcome.Stale, Assert.Single(result.Changes).Outcome);
    }

    [Fact]
    public void RebaseOntoTheSameText()
    {
        var p = P.Accept("c1").WithBrief(Brief.Empty with { Scope = [new TextRange(0, 35)] });

        var result = p.Rebase(p.Base);

        Assert.All(result.Changes, c => Assert.Equal(ChangeRebaseOutcome.Mapped, c.Outcome));
        Assert.Equal(p, result.Proposal);
        Assert.Empty(result.RemovedBriefRanges);
    }

    [Fact]
    public void RebaseOfAnAgentProposalOntoTheSameTextIsEqual()
    {
        var p = AnchoringTests.Anchor(new AgentEdit("i1", "Buyer", "Purchaser"), new AgentEdit("i2", "30 days", "45 days"));

        Assert.Equal(p, p.Rebase(p.Base).Proposal);
    }

    [Fact]
    public void Cancellation()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => P.Rebase("The Buyer shall pay within 60 days.", null, cancelled.Token));
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => P.Rebase(null!));
        Assert.Throws<ArgumentNullException>(() => P.Rebase("x", (ChangeSet)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RebaseOptions { Granularity = (DiffGranularity)9 });
    }

    [Fact]
    public void BriefRangesMove()
    {
        var p = P.WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] });

        var result = p.Rebase("Today, The Buyer shall pay within 30 days.");

        Assert.Equal([new TextRange(27, 14)], result.Proposal.Brief.Scope.AsEnumerable());
    }

    [Fact]
    public void AModifiedBriefRangeGrows()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(20, 14)] });

        var result = p.Rebase("The Buyer shall pay within 120 days.", ChangeSet.Create(35, [new TextEdit(27, 2, "120")]));

        Assert.Equal([new TextRange(20, 15)], result.Proposal.Brief.Protect.AsEnumerable());
    }

    [Fact]
    public void ADeletedBriefRangeIsRemovedAndReported()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5), new TextRange(27, 2)] });

        var result = p.Rebase("The  shall pay within 30 days.", ChangeSet.Create(35, [new TextEdit(4, 5, "")]));

        Assert.Equal([new TextRange(22, 2)], result.Proposal.Brief.Protect.AsEnumerable());
        Assert.Equal([new TextRange(4, 5)], result.RemovedBriefRanges.AsEnumerable());
    }

    [Fact]
    public void IntentRegionsMove()
    {
        var p = Proposal.FromChanges(
            ProposalTests.Base,
            [ProposalTests.I1, ProposalTests.I2 with { Within = [new RegionAnchor("within 30 days")] }],
            [ProposalTests.C1, ProposalTests.C2]);

        var result = p.Rebase("Today, The Buyer shall pay within 30 days.");

        Assert.Equal([new TextRange(27, 14)], result.Proposal.GetIntentRegions("i2").AsEnumerable());
    }

    [Fact]
    public void UnanchoredEditsRetry()
    {
        var p = Proposal.FromEdits(ProposalTests.Base, [ProposalTests.I1], [new AgentEdit("i1", "Seller", "Purchaser")], null, new ProposalOptions { Id = "p" });
        Assert.Single(p.UnanchoredEdits);

        var result = p.Rebase("The Seller shall pay within 30 days.");

        Assert.Empty(result.Proposal.UnanchoredEdits);
        var change = Assert.Single(result.Proposal.Changes);
        Assert.Equal((4, 4, "Purchas"), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void UnanchoredRegionsRetry()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [ProposalTests.I1 with { Within = [new RegionAnchor("Seller")] }], []);
        Assert.Single(p.UnanchoredRegions);

        var result = p.Rebase("The Seller shall pay within 30 days.");

        Assert.Empty(result.Proposal.UnanchoredRegions);
        Assert.Equal([new TextRange(4, 6)], result.Proposal.GetIntentRegions("i1").AsEnumerable());
    }

    [Fact]
    public void ExternalOriginOnAttributedBase()
    {
        var a = P.Accept("c1").Render(PendingPolicy.AsBase);
        var q = Proposal.FromChanges(a, [ProposalTests.I2], [new ProposedChange("k1", "i2", 31, 2, "60")], new ProposalOptions { Id = "q" });

        var rendered = q.Rebase("Today, " + a.Text).Proposal.Render(PendingPolicy.AsProposed);

        Assert.Equal("Today, The Purchaser shall pay within 60 days.", rendered.Text);
        Assert.Equal(new AttributedSpan(0, 7, new ExternalOrigin()), rendered.Spans[0]);
        var purchaser = rendered.Spans.Single(s => s.Start == 11);
        Assert.Equal((9, new ChangeOrigin("p", "c1", "i1", ChangeState.Accepted, null)), (purchaser.Length, purchaser.Origin));
        Assert.Equal(new ChangeOrigin("q", "k1", "i2", ChangeState.Pending, null), rendered.Spans.Single(s => s.Start == 38).Origin);
    }

    [Fact]
    public void APlainBaseStaysPlain()
    {
        var result = P.Rebase("Today, The Buyer shall pay within 30 days.");

        var span = Assert.Single(result.Proposal.Render(PendingPolicy.AsBase).Spans);
        Assert.Equal(new BaseOrigin(0), span.Origin);
    }
}
