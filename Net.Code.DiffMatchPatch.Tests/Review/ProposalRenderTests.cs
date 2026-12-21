#nullable enable

using System;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;
using static Net.Code.DiffMatchPatch.Tests.Review.ProposalTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ProposalRenderTests
{
    [Test]
    public async Task ApplyAndPreview()
    {
        var p = Example().Accept("c1");

        await Assert.That(p.Apply()).IsEqualTo("The Purchaser shall pay within 30 days.");
        await Assert.That(p.Preview()).IsEqualTo("The Purchaser shall pay within 45 days.");
        await Assert.That(p.Render(PendingPolicy.AsBase).Text).IsEqualTo(p.Apply());
        await Assert.That(p.Render(PendingPolicy.AsProposed).Text).IsEqualTo(p.Preview());
    }

    [Test]
    public async Task NothingDecided()
    {
        var p = Example();

        await Assert.That(p.Apply()).IsEqualTo(Base);
        await Assert.That(p.Preview()).IsEqualTo("The Purchaser shall pay within 45 days.");
    }

    [Test]
    public async Task AnUndecidedChoiceGroup()
    {
        var p = ProposalDecisionTests.WithChoice();

        await Assert.That(p.Preview()).IsEqualTo("The Buyer shall pay within 45 days.");
        await Assert.That(p.Choose("c4").Preview()).IsEqualTo("The Customer shall pay within 45 days.");
        await Assert.That(p.Choose("c4").Apply()).IsEqualTo("The Customer shall pay within 30 days.");
    }

    [Test]
    public async Task AnInsertionNextToAReplacement()
    {
        var p = Proposal.FromChanges("abc", [], [new ProposedChange("y", null, 1, 1, "Y"), new ProposedChange("x", null, 1, 0, "X")])
            .Accept("x").Accept("y");

        await Assert.That(p.Apply()).IsEqualTo("aXYc");
    }

    [Test]
    public async Task AModifiedChangeRendersTheReviewersText()
        => await Assert.That(Example().Modify("c2", "60").Apply()).IsEqualTo("The Buyer shall pay within 60 days.");

    [Test]
    public async Task RejectedSupersededStaleAndAlreadyAppliedChangesAreNotRendered()
    {
        await Assert.That(Example().Reject("c2").Preview()).IsEqualTo("The Purchaser shall pay within 30 days.");
        await Assert.That(ProposalDecisionTests.WithChoice().Choose("c4").Reject("c2").Preview()).IsEqualTo("The Customer shall pay within 30 days.");
        await Assert.That(Example().WithState("c2", ChangeState.Stale).Preview()).IsEqualTo("The Purchaser shall pay within 30 days.");
        await Assert.That(Example().WithState("c2", ChangeState.AlreadyApplied).Preview()).IsEqualTo("The Purchaser shall pay within 30 days.");
    }

    [Test]
    public async Task ChangesAtTheStartAndEndOfTheBase()
    {
        var p = Proposal.FromChanges("abc", [],
            [new ProposedChange("a", null, 0, 0, ">"), new ProposedChange("b", null, 0, 1, "A"), new ProposedChange("c", null, 2, 1, ""), new ProposedChange("d", null, 3, 0, "<")]);

        await Assert.That(p.Preview()).IsEqualTo(">Ab<");
        await Assert.That(p.Apply()).IsEqualTo("abc");
    }

    [Test]
    public void AnUnknownPolicyIsRejected()
        => Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Example().Render((PendingPolicy)7));
}
