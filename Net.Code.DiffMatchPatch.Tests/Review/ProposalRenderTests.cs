#nullable enable

using System;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

using static Net.Code.DiffMatchPatch.Tests.Review.ProposalTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ProposalRenderTests
{
    [Fact]
    public void ApplyAndPreview()
    {
        var p = Example().Accept("c1");

        Assert.Equal("The Purchaser shall pay within 30 days.", p.Apply());
        Assert.Equal("The Purchaser shall pay within 45 days.", p.Preview());
        Assert.Equal(p.Apply(), p.Render(PendingPolicy.AsBase).Text);
        Assert.Equal(p.Preview(), p.Render(PendingPolicy.AsProposed).Text);
    }

    [Fact]
    public void NothingDecided()
    {
        var p = Example();

        Assert.Equal(Base, p.Apply());
        Assert.Equal("The Purchaser shall pay within 45 days.", p.Preview());
    }

    [Fact]
    public void AnUndecidedChoiceGroup()
    {
        var p = ProposalDecisionTests.WithChoice();

        Assert.Equal("The Buyer shall pay within 45 days.", p.Preview());
        Assert.Equal("The Customer shall pay within 45 days.", p.Choose("c4").Preview());
        Assert.Equal("The Customer shall pay within 30 days.", p.Choose("c4").Apply());
    }

    [Fact]
    public void AnInsertionNextToAReplacement()
    {
        var p = Proposal.FromChanges("abc", [], [new ProposedChange("y", null, 1, 1, "Y"), new ProposedChange("x", null, 1, 0, "X")])
            .Accept("x").Accept("y");

        Assert.Equal("aXYc", p.Apply());
    }

    [Fact]
    public void AModifiedChangeRendersTheReviewersText()
        => Assert.Equal("The Buyer shall pay within 60 days.", Example().Modify("c2", "60").Apply());

    [Fact]
    public void RejectedSupersededStaleAndAlreadyAppliedChangesAreNotRendered()
    {
        Assert.Equal("The Purchaser shall pay within 30 days.", Example().Reject("c2").Preview());
        Assert.Equal("The Customer shall pay within 30 days.", ProposalDecisionTests.WithChoice().Choose("c4").Reject("c2").Preview());
        Assert.Equal("The Purchaser shall pay within 30 days.", Example().WithState("c2", ChangeState.Stale).Preview());
        Assert.Equal("The Purchaser shall pay within 30 days.", Example().WithState("c2", ChangeState.AlreadyApplied).Preview());
    }

    [Fact]
    public void ChangesAtTheStartAndEndOfTheBase()
    {
        var p = Proposal.FromChanges("abc", [],
            [new ProposedChange("a", null, 0, 0, ">"), new ProposedChange("b", null, 0, 1, "A"), new ProposedChange("c", null, 2, 1, ""), new ProposedChange("d", null, 3, 0, "<")]);

        Assert.Equal(">Ab<", p.Preview());
        Assert.Equal("abc", p.Apply());
    }

    [Fact]
    public void AnUnknownPolicyIsRejected()
        => Assert.Throws<ArgumentOutOfRangeException>(() => Example().Render((PendingPolicy)7));
}
