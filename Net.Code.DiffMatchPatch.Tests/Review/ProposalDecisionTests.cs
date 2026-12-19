#nullable enable

using System;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

using static Net.Code.DiffMatchPatch.Tests.Review.ProposalTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ProposalDecisionTests
{
    // c1 (i1) and c4 (i3) are alternatives in the choice group "party"; c2 (i2) is on its own.
    internal static Proposal WithChoice()
        => Proposal.FromChanges(Base, [I1, I2, I3],
            [C1 with { ChoiceKey = "party" }, C2, new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" }]);

    private static ChangeState StateOf(Proposal p, string changeId) => p.GetChange(changeId).State;

    [Fact]
    public void DecisionsDoNotChangeTheOriginal()
    {
        var p = Example();
        var p2 = p.Accept("c1");

        Assert.Equal(ChangeState.Accepted, StateOf(p2, "c1"));
        Assert.Equal(ChangeState.Pending, StateOf(p, "c1"));
        Assert.Equal(ChangeState.Accepted, p2.Changes[0].State);
        Assert.Equal(ChangeState.Pending, p.Changes[0].State);
    }

    [Fact]
    public void AcceptAndReopen()
        => Assert.Equal(ChangeState.Pending, StateOf(Example().Accept("c1").Reopen("c1"), "c1"));

    [Fact]
    public void Reject()
        => Assert.Equal(ChangeState.Rejected, StateOf(Example().Reject("c2"), "c2"));

    [Fact]
    public void ModifyASuggestion()
    {
        var c2 = Example().Modify("c2", "60").GetChange("c2");

        Assert.Equal(ChangeState.Modified, c2.State);
        Assert.Equal("60", c2.NewText);
        Assert.Equal("45", c2.ProposedText);
    }

    [Fact]
    public void ModifyingTwiceKeepsTheProposedText()
    {
        var c2 = Example().Modify("c2", "60").Modify("c2", "90").GetChange("c2");
        Assert.Equal("90", c2.NewText);
        Assert.Equal("45", c2.ProposedText);
    }

    [Fact]
    public void ReopeningAModifiedChangeRestoresTheProposedText()
    {
        var c2 = Example().Modify("c2", "60").Reopen("c2").GetChange("c2");
        Assert.Equal(ChangeState.Pending, c2.State);
        Assert.Equal("45", c2.NewText);
        Assert.Null(c2.ProposedText);
    }

    [Fact]
    public void ModifyRejectsNull()
        => Assert.Throws<ArgumentNullException>(() => Example().Modify("c2", null!));

    [Fact]
    public void ChooseAnAlternative()
    {
        var p = WithChoice().Choose("c4");

        Assert.Equal(ChangeState.Accepted, StateOf(p, "c4"));
        Assert.Equal(ChangeState.Superseded, StateOf(p, "c1"));
        Assert.Equal(ChangeState.Pending, StateOf(p, "c2"));
    }

    [Fact]
    public void ChoosingAnotherAlternativeSwitchesTheChoice()
    {
        var p = WithChoice().Choose("c4").Choose("c1");

        Assert.Equal(ChangeState.Accepted, StateOf(p, "c1"));
        Assert.Equal(ChangeState.Superseded, StateOf(p, "c4"));
    }

    [Fact]
    public void ChoosingLeavesARejectedAlternativeRejected()
    {
        var p = WithChoice().Reject("c1").Choose("c4");
        Assert.Equal(ChangeState.Rejected, StateOf(p, "c1"));
    }

    [Fact]
    public void AcceptingOneAlternativeDirectlyIsRefused()
    {
        var p = WithChoice();

        var ex = Assert.Throws<InvalidOperationException>(() => p.Accept("c4"));
        Assert.False(p.CanAccept("c4", out var reason));
        Assert.Equal(ex.Message, reason);
        Assert.Contains("Choose", reason);
    }

    [Fact]
    public void ReopeningTheChosenChangeReopensTheGroup()
    {
        var p = WithChoice().Choose("c4").Reopen("c4");

        Assert.Equal(ChangeState.Pending, StateOf(p, "c4"));
        Assert.Equal(ChangeState.Pending, StateOf(p, "c1"));
    }

    [Fact]
    public void RejectingTheChosenChangeReopensTheOthers()
    {
        var p = WithChoice().Choose("c4").Reject("c4");

        Assert.Equal(ChangeState.Rejected, StateOf(p, "c4"));
        Assert.Equal(ChangeState.Pending, StateOf(p, "c1"));
    }

    [Fact]
    public void ReopeningARejectedAlternativeOfADecidedGroupSupersedesIt()
    {
        var p = WithChoice().Reject("c1").Choose("c4");

        var reopened = p.Reopen("c1");
        Assert.Equal(ChangeState.Superseded, StateOf(reopened, "c1"));
        Assert.Equal("The Customer shall pay within 45 days.", reopened.Preview());
        Assert.Equal("The Customer shall pay within 30 days.", reopened.AcceptIntent("i1").Apply());

        var reopenedIntent = p.ReopenIntent("i1");
        Assert.Equal(ChangeState.Superseded, StateOf(reopenedIntent, "c1"));
        Assert.Equal("The Customer shall pay within 45 days.", reopenedIntent.Preview());
    }

    [Fact]
    public void ReopeningARejectedAlternativeOfAnUndecidedGroupMakesItPending()
        => Assert.Equal(ChangeState.Pending, StateOf(WithChoice().Reject("c1").Reopen("c1"), "c1"));

    [Fact]
    public void ModifyingAnUnchosenAlternativeIsRefused()
    {
        var p = WithChoice();

        Assert.Throws<InvalidOperationException>(() => p.Modify("c4", "Client"));
        var modified = p.Choose("c4").Modify("c4", "Client");
        Assert.Equal(ChangeState.Modified, StateOf(modified, "c4"));
        Assert.Equal(ChangeState.Superseded, StateOf(modified, "c1"));
    }

    [Fact]
    public void ChoosingAChangeOutsideAGroupIsRefused()
        => Assert.Throws<InvalidOperationException>(() => Example().Choose("c1"));

    [Fact]
    public void UnknownIdsThrowArgumentException()
    {
        var p = Example();

        Assert.Throws<ArgumentException>(() => p.Accept("c9"));
        Assert.Throws<ArgumentException>(() => p.CanAccept("c9", out _));
        Assert.Throws<ArgumentException>(() => p.CanChoose("c9", out _));
        Assert.Throws<ArgumentNullException>(() => p.Reject(null!));
    }

    [Fact]
    public void DecisionMetadataIsStoredOnTheDecidedChange()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1", Comment: "Defined term");
        var p = Example().Accept("c1", metadata);

        Assert.Equal(metadata, p.GetChange("c1").Decision);
        Assert.Null(p.GetChange("c2").Decision);
    }

    [Fact]
    public void ChooseStoresTheMetadataOnEveryChangeItDecides()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1");
        var p = WithChoice().Choose("c4", metadata);

        Assert.Equal(metadata, p.GetChange("c4").Decision);
        Assert.Equal(metadata, p.GetChange("c1").Decision);
    }

    [Fact]
    public void ANoOpDecisionReturnsAnEqualProposal()
    {
        var p = Example().Accept("c1");
        Assert.Equal(p, p.Accept("c1"));
    }

    [Theory]
    [InlineData(ChangeState.Stale)]
    [InlineData(ChangeState.AlreadyApplied)]
    public void RebaseStatesRefuseAcceptModifyAndReopen(ChangeState state)
    {
        var p = Example().WithState("c2", state);

        Assert.Throws<InvalidOperationException>(() => p.Accept("c2"));
        Assert.Throws<InvalidOperationException>(() => p.Modify("c2", "60"));
        Assert.Throws<InvalidOperationException>(() => p.Reopen("c2"));
    }

    [Fact]
    public void AStaleChangeCanBeRejected()
        => Assert.Equal(ChangeState.Rejected, StateOf(Example().WithState("c2", ChangeState.Stale).Reject("c2"), "c2"));

    [Fact]
    public void AnAlreadyAppliedChangeCannotBeRejected()
        => Assert.Throws<InvalidOperationException>(() => Example().WithState("c2", ChangeState.AlreadyApplied).Reject("c2"));

    public static TheoryData<ChangeState, string, ChangeState?> SingleChangeTable => new()
    {
        { ChangeState.Pending, "Accept", ChangeState.Accepted },
        { ChangeState.Pending, "Reject", ChangeState.Rejected },
        { ChangeState.Pending, "Modify", ChangeState.Modified },
        { ChangeState.Pending, "Reopen", ChangeState.Pending },
        { ChangeState.Pending, "Choose", null },
        { ChangeState.Accepted, "Accept", ChangeState.Accepted },
        { ChangeState.Accepted, "Reject", ChangeState.Rejected },
        { ChangeState.Accepted, "Modify", ChangeState.Modified },
        { ChangeState.Accepted, "Reopen", ChangeState.Pending },
        { ChangeState.Modified, "Accept", ChangeState.Modified },
        { ChangeState.Modified, "Reject", ChangeState.Rejected },
        { ChangeState.Modified, "Modify", ChangeState.Modified },
        { ChangeState.Modified, "Reopen", ChangeState.Pending },
        { ChangeState.Rejected, "Accept", ChangeState.Accepted },
        { ChangeState.Rejected, "Reject", ChangeState.Rejected },
        { ChangeState.Rejected, "Modify", ChangeState.Modified },
        { ChangeState.Rejected, "Reopen", ChangeState.Pending },
        { ChangeState.Stale, "Accept", null },
        { ChangeState.Stale, "Reject", ChangeState.Rejected },
        { ChangeState.Stale, "Modify", null },
        { ChangeState.Stale, "Reopen", null },
        { ChangeState.Stale, "Choose", null },
        { ChangeState.AlreadyApplied, "Accept", null },
        { ChangeState.AlreadyApplied, "Reject", null },
        { ChangeState.AlreadyApplied, "Modify", null },
        { ChangeState.AlreadyApplied, "Reopen", null },
        { ChangeState.AlreadyApplied, "Choose", null },
    };

    [Theory]
    [MemberData(nameof(SingleChangeTable))]
    public void TheStateTableForAChangeOutsideAGroup(ChangeState from, string decision, ChangeState? expected)
        => AssertDecision(Reach(Example(), "c2", from), "c2", decision, expected);

    public static TheoryData<ChangeState, string, ChangeState?> GroupTable => new()
    {
        { ChangeState.Pending, "Accept", null },
        { ChangeState.Pending, "Reject", ChangeState.Rejected },
        { ChangeState.Pending, "Modify", null },
        { ChangeState.Pending, "Reopen", ChangeState.Pending },
        { ChangeState.Pending, "Choose", ChangeState.Accepted },
        { ChangeState.Accepted, "Accept", ChangeState.Accepted },
        { ChangeState.Accepted, "Reject", ChangeState.Rejected },
        { ChangeState.Accepted, "Modify", ChangeState.Modified },
        { ChangeState.Accepted, "Reopen", ChangeState.Pending },
        { ChangeState.Accepted, "Choose", ChangeState.Accepted },
        { ChangeState.Modified, "Choose", ChangeState.Modified },
        { ChangeState.Rejected, "Accept", null },
        { ChangeState.Rejected, "Choose", ChangeState.Accepted },
        { ChangeState.Superseded, "Accept", null },
        { ChangeState.Superseded, "Reject", null },
        { ChangeState.Superseded, "Modify", null },
        { ChangeState.Superseded, "Reopen", null },
        { ChangeState.Superseded, "Choose", ChangeState.Accepted },
        { ChangeState.Stale, "Choose", null },
        { ChangeState.AlreadyApplied, "Choose", null },
    };

    [Theory]
    [MemberData(nameof(GroupTable))]
    public void TheStateTableForAChangeInAGroup(ChangeState from, string decision, ChangeState? expected)
        => AssertDecision(Reach(WithChoice(), "c1", from), "c1", decision, expected);

    private static Proposal Reach(Proposal p, string changeId, ChangeState state)
    {
        var inGroup = p.GetChange(changeId).ChoiceKey is not null;
        var reached = state switch
        {
            ChangeState.Pending => p,
            ChangeState.Accepted => inGroup ? p.Choose(changeId) : p.Accept(changeId),
            ChangeState.Modified => (inGroup ? p.Choose(changeId) : p).Modify(changeId, "Modified"),
            ChangeState.Rejected => p.Reject(changeId),
            ChangeState.Superseded => p.Choose("c4"),
            _ => p.WithState(changeId, state),
        };
        Assert.Equal(state, StateOf(reached, changeId));
        return reached;
    }

    private static void AssertDecision(Proposal p, string changeId, string decision, ChangeState? expected)
    {
        Func<Proposal> act = decision switch
        {
            "Accept" => () => p.Accept(changeId),
            "Reject" => () => p.Reject(changeId),
            "Modify" => () => p.Modify(changeId, "Modified"),
            "Reopen" => () => p.Reopen(changeId),
            "Choose" => () => p.Choose(changeId),
            _ => throw new ArgumentOutOfRangeException(nameof(decision)),
        };
        string? reason = null;
        var can = decision switch
        {
            "Accept" => p.CanAccept(changeId, out reason),
            "Reject" => p.CanReject(changeId, out reason),
            "Modify" => p.CanModify(changeId, out reason),
            "Reopen" => p.CanReopen(changeId, out reason),
            _ => p.CanChoose(changeId, out reason),
        };

        if (expected is null)
        {
            var ex = Assert.Throws<InvalidOperationException>(act);
            Assert.False(can);
            Assert.Equal(ex.Message, reason);
        }
        else
        {
            Assert.Equal(expected, StateOf(act(), changeId));
            Assert.True(can);
            Assert.Null(reason);
        }
    }
}
