#nullable enable

using System;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;
using static Net.Code.DiffMatchPatch.Tests.Review.ProposalTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ProposalDecisionTests
{
    // c1 (i1) and c4 (i3) are alternatives in the choice group "party"; c2 (i2) is on its own.
    internal static Proposal WithChoice()
        => Proposal.FromChanges(Base, [I1, I2, I3],
            [C1 with { ChoiceKey = "party" }, C2, new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" }]);

    private static ChangeState StateOf(Proposal p, string changeId) => p.GetChange(changeId).State;

    [Test]
    public async Task DecisionsDoNotChangeTheOriginal()
    {
        var p = Example();
        var p2 = p.Accept("c1");

        await Assert.That(StateOf(p2, "c1")).IsEqualTo(ChangeState.Accepted);
        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Pending);
        await Assert.That(p2.Changes[0].State).IsEqualTo(ChangeState.Accepted);
        await Assert.That(p.Changes[0].State).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task AcceptAndReopen()
        => await Assert.That(StateOf(Example().Accept("c1").Reopen("c1"), "c1")).IsEqualTo(ChangeState.Pending);

    [Test]
    public async Task Reject()
        => await Assert.That(StateOf(Example().Reject("c2"), "c2")).IsEqualTo(ChangeState.Rejected);

    [Test]
    public async Task ModifyASuggestion()
    {
        var c2 = Example().Modify("c2", "60").GetChange("c2");

        await Assert.That(c2.State).IsEqualTo(ChangeState.Modified);
        await Assert.That(c2.NewText).IsEqualTo("60");
        await Assert.That(c2.ProposedText).IsEqualTo("45");
    }

    [Test]
    public async Task ModifyingTwiceKeepsTheProposedText()
    {
        var c2 = Example().Modify("c2", "60").Modify("c2", "90").GetChange("c2");
        await Assert.That(c2.NewText).IsEqualTo("90");
        await Assert.That(c2.ProposedText).IsEqualTo("45");
    }

    [Test]
    public async Task ReopeningAModifiedChangeRestoresTheProposedText()
    {
        var c2 = Example().Modify("c2", "60").Reopen("c2").GetChange("c2");
        await Assert.That(c2.State).IsEqualTo(ChangeState.Pending);
        await Assert.That(c2.NewText).IsEqualTo("45");
        await Assert.That(c2.ProposedText).IsNull();
    }

    [Test]
    public void ModifyRejectsNull()
        => Assert.ThrowsExactly<ArgumentNullException>(() => Example().Modify("c2", null!));

    [Test]
    public async Task ChooseAnAlternative()
    {
        var p = WithChoice().Choose("c4");

        await Assert.That(StateOf(p, "c4")).IsEqualTo(ChangeState.Accepted);
        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Superseded);
        await Assert.That(StateOf(p, "c2")).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task ChoosingAnotherAlternativeSwitchesTheChoice()
    {
        var p = WithChoice().Choose("c4").Choose("c1");

        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Accepted);
        await Assert.That(StateOf(p, "c4")).IsEqualTo(ChangeState.Superseded);
    }

    [Test]
    public async Task ChoosingLeavesARejectedAlternativeRejected()
    {
        var p = WithChoice().Reject("c1").Choose("c4");
        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Rejected);
    }

    [Test]
    public async Task AcceptingOneAlternativeDirectlyIsRefused()
    {
        var p = WithChoice();

        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => p.Accept("c4"));
        await Assert.That(p.CanAccept("c4", out var reason)).IsFalse();
        await Assert.That(reason).IsEqualTo(ex.Message);
        await Assert.That(reason).Contains("Choose");
    }

    [Test]
    public async Task ReopeningTheChosenChangeReopensTheGroup()
    {
        var p = WithChoice().Choose("c4").Reopen("c4");

        await Assert.That(StateOf(p, "c4")).IsEqualTo(ChangeState.Pending);
        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task RejectingTheChosenChangeReopensTheOthers()
    {
        var p = WithChoice().Choose("c4").Reject("c4");

        await Assert.That(StateOf(p, "c4")).IsEqualTo(ChangeState.Rejected);
        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task ReopeningARejectedAlternativeOfADecidedGroupSupersedesIt()
    {
        var p = WithChoice().Reject("c1").Choose("c4");

        var reopened = p.Reopen("c1");
        await Assert.That(StateOf(reopened, "c1")).IsEqualTo(ChangeState.Superseded);
        await Assert.That(reopened.Preview()).IsEqualTo("The Customer shall pay within 45 days.");
        await Assert.That(reopened.AcceptIntent("i1").Apply()).IsEqualTo("The Customer shall pay within 30 days.");

        var reopenedIntent = p.ReopenIntent("i1");
        await Assert.That(StateOf(reopenedIntent, "c1")).IsEqualTo(ChangeState.Superseded);
        await Assert.That(reopenedIntent.Preview()).IsEqualTo("The Customer shall pay within 45 days.");
    }

    [Test]
    public async Task ReopeningARejectedAlternativeOfAnUndecidedGroupMakesItPending()
        => await Assert.That(StateOf(WithChoice().Reject("c1").Reopen("c1"), "c1")).IsEqualTo(ChangeState.Pending);

    [Test]
    public async Task ModifyingAnUnchosenAlternativeIsRefused()
    {
        var p = WithChoice();

        Assert.ThrowsExactly<InvalidOperationException>(() => p.Modify("c4", "Client"));
        var modified = p.Choose("c4").Modify("c4", "Client");
        await Assert.That(StateOf(modified, "c4")).IsEqualTo(ChangeState.Modified);
        await Assert.That(StateOf(modified, "c1")).IsEqualTo(ChangeState.Superseded);
    }

    [Test]
    public void ChoosingAChangeOutsideAGroupIsRefused()
        => Assert.ThrowsExactly<InvalidOperationException>(() => Example().Choose("c1"));

    [Test]
    public void UnknownIdsThrowArgumentException()
    {
        var p = Example();

        Assert.ThrowsExactly<ArgumentException>(() => p.Accept("c9"));
        Assert.ThrowsExactly<ArgumentException>(() => p.CanAccept("c9", out _));
        Assert.ThrowsExactly<ArgumentException>(() => p.CanChoose("c9", out _));
        Assert.ThrowsExactly<ArgumentNullException>(() => p.Reject(null!));
    }

    [Test]
    public async Task DecisionMetadataIsStoredOnTheDecidedChange()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1", Comment: "Defined term");
        var p = Example().Accept("c1", metadata);

        await Assert.That(p.GetChange("c1").Decision).IsEqualTo(metadata);
        await Assert.That(p.GetChange("c2").Decision).IsNull();
    }

    [Test]
    public async Task ChooseStoresTheMetadataOnEveryChangeItDecides()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1");
        var p = WithChoice().Choose("c4", metadata);

        await Assert.That(p.GetChange("c4").Decision).IsEqualTo(metadata);
        await Assert.That(p.GetChange("c1").Decision).IsEqualTo(metadata);
    }

    [Test]
    public async Task ANoOpDecisionReturnsAnEqualProposal()
    {
        var p = Example().Accept("c1");
        await Assert.That(p.Accept("c1")).IsEqualTo(p);
    }

    [Test]
    [Arguments(ChangeState.Stale)]
    [Arguments(ChangeState.AlreadyApplied)]
    public void RebaseStatesRefuseAcceptModifyAndReopen(ChangeState state)
    {
        var p = Example().WithState("c2", state);

        Assert.ThrowsExactly<InvalidOperationException>(() => p.Accept("c2"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Modify("c2", "60"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Reopen("c2"));
    }

    [Test]
    public async Task AStaleChangeCanBeRejected()
        => await Assert.That(StateOf(Example().WithState("c2", ChangeState.Stale).Reject("c2"), "c2")).IsEqualTo(ChangeState.Rejected);

    [Test]
    public void AnAlreadyAppliedChangeCannotBeRejected()
        => Assert.ThrowsExactly<InvalidOperationException>(() => Example().WithState("c2", ChangeState.AlreadyApplied).Reject("c2"));

    public static List<(ChangeState, string, ChangeState?)> SingleChangeTable => new()
    {
        (ChangeState.Pending, "Accept", ChangeState.Accepted),
        (ChangeState.Pending, "Reject", ChangeState.Rejected),
        (ChangeState.Pending, "Modify", ChangeState.Modified),
        (ChangeState.Pending, "Reopen", ChangeState.Pending),
        (ChangeState.Pending, "Choose", null),
        (ChangeState.Accepted, "Accept", ChangeState.Accepted),
        (ChangeState.Accepted, "Reject", ChangeState.Rejected),
        (ChangeState.Accepted, "Modify", ChangeState.Modified),
        (ChangeState.Accepted, "Reopen", ChangeState.Pending),
        (ChangeState.Modified, "Accept", ChangeState.Modified),
        (ChangeState.Modified, "Reject", ChangeState.Rejected),
        (ChangeState.Modified, "Modify", ChangeState.Modified),
        (ChangeState.Modified, "Reopen", ChangeState.Pending),
        (ChangeState.Rejected, "Accept", ChangeState.Accepted),
        (ChangeState.Rejected, "Reject", ChangeState.Rejected),
        (ChangeState.Rejected, "Modify", ChangeState.Modified),
        (ChangeState.Rejected, "Reopen", ChangeState.Pending),
        (ChangeState.Stale, "Accept", null),
        (ChangeState.Stale, "Reject", ChangeState.Rejected),
        (ChangeState.Stale, "Modify", null),
        (ChangeState.Stale, "Reopen", null),
        (ChangeState.Stale, "Choose", null),
        (ChangeState.AlreadyApplied, "Accept", null),
        (ChangeState.AlreadyApplied, "Reject", null),
        (ChangeState.AlreadyApplied, "Modify", null),
        (ChangeState.AlreadyApplied, "Reopen", null),
        (ChangeState.AlreadyApplied, "Choose", null),
    };

    [Test]
    [MethodDataSource(nameof(SingleChangeTable))]
    public async Task TheStateTableForAChangeOutsideAGroup(ChangeState from, string decision, ChangeState? expected)
        => await AssertDecision(await Reach(Example(), "c2", from), "c2", decision, expected);

    public static List<(ChangeState, string, ChangeState?)> GroupTable => new()
    {
        (ChangeState.Pending, "Accept", null),
        (ChangeState.Pending, "Reject", ChangeState.Rejected),
        (ChangeState.Pending, "Modify", null),
        (ChangeState.Pending, "Reopen", ChangeState.Pending),
        (ChangeState.Pending, "Choose", ChangeState.Accepted),
        (ChangeState.Accepted, "Accept", ChangeState.Accepted),
        (ChangeState.Accepted, "Reject", ChangeState.Rejected),
        (ChangeState.Accepted, "Modify", ChangeState.Modified),
        (ChangeState.Accepted, "Reopen", ChangeState.Pending),
        (ChangeState.Accepted, "Choose", ChangeState.Accepted),
        (ChangeState.Modified, "Choose", ChangeState.Modified),
        (ChangeState.Rejected, "Accept", null),
        (ChangeState.Rejected, "Choose", ChangeState.Accepted),
        (ChangeState.Superseded, "Accept", null),
        (ChangeState.Superseded, "Reject", null),
        (ChangeState.Superseded, "Modify", null),
        (ChangeState.Superseded, "Reopen", null),
        (ChangeState.Superseded, "Choose", ChangeState.Accepted),
        (ChangeState.Stale, "Choose", null),
        (ChangeState.AlreadyApplied, "Choose", null),
    };

    [Test]
    [MethodDataSource(nameof(GroupTable))]
    public async Task TheStateTableForAChangeInAGroup(ChangeState from, string decision, ChangeState? expected)
        => await AssertDecision(await Reach(WithChoice(), "c1", from), "c1", decision, expected);

    private static async Task<Proposal> Reach(Proposal p, string changeId, ChangeState state)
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
        await Assert.That(StateOf(reached, changeId)).IsEqualTo(state);
        return reached;
    }

    private static async Task AssertDecision(Proposal p, string changeId, string decision, ChangeState? expected)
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
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => act());
            await Assert.That(can).IsFalse();
            await Assert.That(reason).IsEqualTo(ex.Message);
        }
        else
        {
            await Assert.That(StateOf(act(), changeId)).IsEqualTo(expected);
            await Assert.That(can).IsTrue();
            await Assert.That(reason).IsNull();
        }
    }
}
