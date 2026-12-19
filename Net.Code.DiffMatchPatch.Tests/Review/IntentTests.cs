#nullable enable

using System;
using System.Linq;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

using static Net.Code.DiffMatchPatch.Tests.Review.ProposalTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class IntentTests
{
    private static readonly ProposedChange C3 = new("c3", "i1", 35, 0, " Interest applies.");

    // i1 is atomic with c1 and c3; i2 has c2.
    private static Proposal Atomic() => Proposal.FromChanges(Base, [I1, I2], [C1, C2, C3]);

    // i1 requires i2.
    private static Proposal Dependent() => Proposal.FromChanges(Base, [I1 with { Requires = ["i2"] }, I2], [C1, C2]);

    private static ChangeState StateOf(Proposal p, string changeId) => p.GetChange(changeId).State;

    [Fact]
    public void AnIntentIsAtomicByDefault()
    {
        Assert.Equal(Cohesion.Atomic, I1.Cohesion);
        Assert.Empty(I1.Requires);
        Assert.Null(I1.SplitBy);
    }

    [Fact]
    public void InvalidIntentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new Intent(null!, "x"));
        Assert.Throws<ArgumentException>(() => new Intent("", "x"));
        Assert.Throws<ArgumentNullException>(() => new Intent("i1", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => I1 with { Cohesion = (Cohesion)7 });
    }

    [Fact]
    public void AnAtomicIntentIsDecidedAsAWhole()
    {
        var p = Atomic();

        Assert.Throws<InvalidOperationException>(() => p.Accept("c1"));
        var accepted = p.AcceptIntent("i1");
        Assert.Equal(ChangeState.Accepted, StateOf(accepted, "c1"));
        Assert.Equal(ChangeState.Accepted, StateOf(accepted, "c3"));
        Assert.Equal(ChangeState.Pending, StateOf(accepted, "c2"));
    }

    [Fact]
    public void OneChangeOfAnAtomicIntentCannotBeRejectedOrReopened()
    {
        var p = Atomic();

        Assert.Throws<InvalidOperationException>(() => p.Reject("c1"));
        Assert.Throws<InvalidOperationException>(() => p.AcceptIntent("i1").Reopen("c1"));
        Assert.False(p.CanReject("c1", out var reason));
        Assert.Contains("RejectIntent", reason);
    }

    [Fact]
    public void OneChangeOfAnAcceptedAtomicIntentCanBeModified()
    {
        var p = Atomic();

        Assert.Throws<InvalidOperationException>(() => p.Modify("c1", "Client"));
        var modified = p.AcceptIntent("i1").Modify("c1", "Client");
        Assert.Equal(ChangeState.Modified, StateOf(modified, "c1"));
        Assert.Equal(IntentStatus.Accepted, modified.GetIntentStatus("i1"));
    }

    [Fact]
    public void AnIntentWithOneChangeBehavesTheSameWhateverItsCohesion()
        => Assert.Equal(ChangeState.Accepted, StateOf(Example().Accept("c2").Reject("c2").Accept("c2"), "c2"));

    [Fact]
    public void SplitAnAtomicIntent()
    {
        var p = Atomic().Split("i1").Accept("c1");

        Assert.Equal(ChangeState.Accepted, StateOf(p, "c1"));
        Assert.Equal(ChangeState.Pending, StateOf(p, "c3"));
        var i1 = p.GetIntent("i1");
        Assert.Equal(Cohesion.Divisible, i1.Cohesion);
        Assert.NotNull(i1.SplitBy);
        Assert.Equal(IntentStatus.Partial, p.GetIntentStatus("i1"));
    }

    [Fact]
    public void SplitRecordsTheMetadata()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1", Comment: "Only the first place");
        Assert.Equal(metadata, Atomic().Split("i1", metadata).GetIntent("i1").SplitBy);
    }

    [Fact]
    public void SplittingADivisibleIntentChangesNothing()
    {
        var p = Proposal.FromChanges(Base, [I1 with { Cohesion = Cohesion.Divisible }], [C1, C3]);
        Assert.Equal(p, p.Split("i1"));
    }

    [Fact]
    public void ADependencyMustBeAcceptedFirst()
    {
        var p = Dependent();

        Assert.Throws<InvalidOperationException>(() => p.AcceptIntent("i1"));
        Assert.Throws<InvalidOperationException>(() => p.Accept("c1"));
        Assert.False(p.CanAcceptIntent("i1", out var reason));
        Assert.Contains("i2", reason);
        var accepted = p.AcceptIntent("i2").AcceptIntent("i1");
        Assert.Equal(IntentStatus.Accepted, accepted.GetIntentStatus("i1"));
    }

    [Fact]
    public void APartialDependencyIsEnough()
    {
        var p = Proposal.FromChanges(Base, [I1 with { Requires = ["i2"] }, I2 with { Cohesion = Cohesion.Divisible }],
            [C1, C2, new ProposedChange("c3", "i2", 35, 0, " Interest applies.")]);

        var accepted = p.Accept("c2").Reject("c3").AcceptIntent("i1");
        Assert.Equal(IntentStatus.Partial, accepted.GetIntentStatus("i2"));
        Assert.Equal(IntentStatus.Accepted, accepted.GetIntentStatus("i1"));
    }

    [Fact]
    public void ARequiredIntentCannotBeWithdrawnUnderAnAcceptedDependant()
    {
        var p = Dependent().AcceptIntent("i2").AcceptIntent("i1");

        Assert.Throws<InvalidOperationException>(() => p.RejectIntent("i2"));
        Assert.Throws<InvalidOperationException>(() => p.ReopenIntent("i2"));
        Assert.Throws<InvalidOperationException>(() => p.Reject("c2"));
        Assert.Throws<InvalidOperationException>(() => p.Reopen("c2"));
        Assert.Throws<InvalidOperationException>(() => p.Split("i2"));
        Assert.False(p.CanRejectIntent("i2", out var reason));
        Assert.Contains("i1", reason);
        Assert.False(p.CanSplit("i2", out _));

        var withdrawn = p.RejectIntent("i1").RejectIntent("i2");
        Assert.Equal(IntentStatus.Rejected, withdrawn.GetIntentStatus("i2"));
    }

    [Fact]
    public void BlockedByARejectedDependency()
    {
        var p = Dependent().RejectIntent("i2");

        Assert.Equal(IntentStatus.Blocked, p.GetIntentStatus("i1"));
        Assert.Throws<InvalidOperationException>(() => p.AcceptIntent("i1"));
        Assert.Throws<InvalidOperationException>(() => p.Accept("c1"));
    }

    [Fact]
    public void BlockedIsTransitive()
    {
        var i3 = new Intent("i3", "Interest") { Requires = ["i1"] };
        var p = Proposal.FromChanges(Base, [I1 with { Requires = ["i2"] }, I2, i3], [C1, C2, C3 with { IntentId = "i3" }]).RejectIntent("i2");

        Assert.Equal(IntentStatus.Blocked, p.GetIntentStatus("i3"));
    }

    [Fact]
    public void BlockedByASupersededDependency()
    {
        var p = Proposal.FromChanges(Base, [I1, I2 with { Requires = ["i1"] }, I3],
            [C1 with { ChoiceKey = "party" }, C2, new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" }]).Choose("c4");

        Assert.Equal(IntentStatus.Superseded, p.GetIntentStatus("i1"));
        Assert.Equal(IntentStatus.Blocked, p.GetIntentStatus("i2"));
    }

    [Fact]
    public void ChoosingAnAlternativeUnderAnAcceptedDependantIsRefused()
    {
        var p = Proposal.FromChanges(Base, [I1, I2 with { Requires = ["i1"] }, I3],
            [C1 with { ChoiceKey = "party" }, C2, new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" }])
            .Choose("c1").AcceptIntent("i2");

        Assert.Throws<InvalidOperationException>(() => p.Choose("c4"));
    }

    [Fact]
    public void ACycleIsRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1 with { Requires = ["i2"] }, I2 with { Requires = ["i1"] }], [C1, C2]));

    [Fact]
    public void AnIntentRequiringItselfIsRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1 with { Requires = ["i1"] }], [C1]));

    [Fact]
    public void ALongerCycleIsRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base,
            [I1 with { Requires = ["i2"] }, I2 with { Requires = ["i3"] }, I3 with { Requires = ["i1"] }], []));

    [Fact]
    public void AnUnknownRequiredIntentIsRejected()
    {
        Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1 with { Requires = ["i9"] }], [C1]));
        Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1 with { Requires = [null!] }], [C1]));
    }

    [Fact]
    public void UnknownIntentIdsThrowArgumentException()
    {
        var p = Example();

        Assert.Throws<ArgumentException>(() => p.AcceptIntent("i9"));
        Assert.Throws<ArgumentException>(() => p.CanSplit("i9", out _));
        Assert.Throws<ArgumentException>(() => p.GetIntentStatus("i9"));
        Assert.Throws<ArgumentNullException>(() => p.RejectIntent(null!));
    }

    [Fact]
    public void StatusPending()
        => Assert.Equal(IntentStatus.Pending, Atomic().GetIntentStatus("i1"));

    [Fact]
    public void StatusAcceptedWithModifiedAndAlreadyAppliedChanges()
    {
        var p = Atomic().AcceptIntent("i1").Modify("c1", "Client").WithState("c3", ChangeState.AlreadyApplied);
        Assert.Equal(IntentStatus.Accepted, p.GetIntentStatus("i1"));
    }

    [Fact]
    public void StatusRejected()
        => Assert.Equal(IntentStatus.Rejected, Atomic().RejectIntent("i1").GetIntentStatus("i1"));

    [Fact]
    public void StatusPartial()
        => Assert.Equal(IntentStatus.Partial, Atomic().Split("i1").Accept("c1").Reject("c3").GetIntentStatus("i1"));

    [Fact]
    public void AStaleChangeCountsAsPending()
        => Assert.Equal(IntentStatus.Pending, Atomic().WithState("c3", ChangeState.Stale).GetIntentStatus("i1"));

    [Fact]
    public void AnIntentWithoutChangesIsPending()
        => Assert.Equal(IntentStatus.Pending, Proposal.FromChanges(Base, [I1], []).GetIntentStatus("i1"));

    [Fact]
    public void AStaleChangeKeepsAnIntentPartial()
    {
        // i1 is atomic with 14 changes: the first 14 characters of the base, each replaced by its upper case.
        var changes = Enumerable.Range(0, 14).Select(i => new ProposedChange($"c{i + 1}", "i1", i, 1, Base[i].ToString().ToUpperInvariant()));
        var p = Proposal.FromChanges(Base, [I1], changes).AcceptIntent("i1").WithState("c14", ChangeState.Stale);

        Assert.Equal(IntentStatus.Partial, p.GetIntentStatus("i1"));
        Assert.Throws<InvalidOperationException>(() => p.AcceptIntent("i1"));
        var rejected = p.Reject("c14");
        Assert.Equal(ChangeState.Rejected, StateOf(rejected, "c14"));
        Assert.Equal(IntentStatus.Partial, rejected.GetIntentStatus("i1"));
    }

    [Fact]
    public void ChoosingAnIntentsAlternative()
    {
        var p = ProposalDecisionTests.WithChoice().Choose("c4");

        Assert.Equal(IntentStatus.Accepted, p.GetIntentStatus("i3"));
        Assert.Equal(IntentStatus.Superseded, p.GetIntentStatus("i1"));
    }

    [Fact]
    public void ChoosingRefusesToSupersedeOnePlaceOfAnAtomicIntent()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1, I2, I3], [C1 with { ChoiceKey = "party" }, C2, C3, c4]);

        Assert.Throws<InvalidOperationException>(() => p.Choose("c4"));
        Assert.False(p.CanChoose("c4", out var reason));
        Assert.Contains("i1", reason);
        Assert.Equal(ChangeState.Superseded, StateOf(p.Split("i1").Choose("c4"), "c1"));
        Assert.Equal(ChangeState.Rejected, StateOf(p.RejectIntent("i1").Choose("c4"), "c1"));
    }

    [Fact]
    public void AnAtomicIntentWithAnAlternativeIsAcceptedAfterTheChoice()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1, I2, I3], [C1 with { ChoiceKey = "party" }, C2, C3, c4]);

        Assert.Throws<InvalidOperationException>(() => p.AcceptIntent("i1"));
        var accepted = p.Choose("c1").AcceptIntent("i1");
        Assert.Equal(IntentStatus.Accepted, accepted.GetIntentStatus("i1"));
        Assert.Equal(IntentStatus.Superseded, accepted.GetIntentStatus("i3"));
    }

    [Fact]
    public void RejectIntentLeavesSupersededAndAlreadyAppliedChanges()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1 with { Cohesion = Cohesion.Divisible }, I2, I3],
                [C1 with { ChoiceKey = "party" }, C2 with { IntentId = "i1" }, C3, c4])
            .Choose("c4")
            .WithState("c2", ChangeState.AlreadyApplied)
            .RejectIntent("i1");

        Assert.Equal(ChangeState.Superseded, StateOf(p, "c1"));
        Assert.Equal(ChangeState.AlreadyApplied, StateOf(p, "c2"));
        Assert.Equal(ChangeState.Rejected, StateOf(p, "c3"));
    }

    [Fact]
    public void RejectIntentRejectsPendingAcceptedModifiedAndStaleChanges()
    {
        var p = Proposal.FromChanges(Base, [I1 with { Cohesion = Cohesion.Divisible }],
                [C1, C2 with { IntentId = "i1" }, C3, new ProposedChange("c5", "i1", 0, 3, "A")])
            .Accept("c1").Modify("c2", "60").WithState("c3", ChangeState.Stale)
            .RejectIntent("i1");

        Assert.All(p.Changes, c => Assert.Equal(ChangeState.Rejected, c.State));
        Assert.Equal(IntentStatus.Rejected, p.GetIntentStatus("i1"));
    }

    [Fact]
    public void ReopenIntentReopensDecidedChanges()
    {
        var p = Atomic().AcceptIntent("i1").ReopenIntent("i1");
        Assert.Equal(IntentStatus.Pending, p.GetIntentStatus("i1"));
        Assert.Equal(IntentStatus.Pending, Atomic().RejectIntent("i1").ReopenIntent("i1").GetIntentStatus("i1"));
    }

    [Fact]
    public void ReopenIntentOfTheChosenChangeReopensTheGroup()
    {
        var p = ProposalDecisionTests.WithChoice().Choose("c4").ReopenIntent("i3");

        Assert.Equal(ChangeState.Pending, StateOf(p, "c4"));
        Assert.Equal(ChangeState.Pending, StateOf(p, "c1"));
    }

    [Fact]
    public void IntentDecisionsStoreTheMetadata()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1");
        var p = Atomic().AcceptIntent("i1", metadata);

        Assert.Equal(metadata, p.GetChange("c1").Decision);
        Assert.Equal(metadata, p.GetChange("c3").Decision);
    }

    [Fact]
    public void TheCanMethodsOfIntentsGiveTheExceptionsReasons()
    {
        var p = Dependent().AcceptIntent("i2").AcceptIntent("i1");

        AssertAgree(() => p.RejectIntent("i2"), p.CanRejectIntent("i2", out var reason), reason);
        AssertAgree(() => p.ReopenIntent("i2"), p.CanReopenIntent("i2", out reason), reason);
        AssertAgree(() => p.Split("i2"), p.CanSplit("i2", out reason), reason);
        AssertAgree(() => Dependent().AcceptIntent("i1"), Dependent().CanAcceptIntent("i1", out reason), reason);
        Assert.True(p.CanRejectIntent("i1", out reason));
        Assert.Null(reason);

        static void AssertAgree(Func<Proposal> act, bool can, string? reason)
        {
            var ex = Assert.Throws<InvalidOperationException>(act);
            Assert.False(can);
            Assert.Equal(ex.Message, reason);
        }
    }
}
