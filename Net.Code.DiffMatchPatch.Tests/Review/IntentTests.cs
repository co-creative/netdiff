#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;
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

    [Test]
    public async Task AnIntentIsAtomicByDefault()
    {
        await Assert.That(I1.Cohesion).IsEqualTo(Cohesion.Atomic);
        await Assert.That(I1.Requires).IsEmpty();
        await Assert.That(I1.SplitBy).IsNull();
    }

    [Test]
    public void InvalidIntentsAreRejected()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new Intent(null!, "x"));
        Assert.ThrowsExactly<ArgumentException>(() => new Intent("", "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => new Intent("i1", null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = I1 with { Cohesion = (Cohesion)7 });
    }

    [Test]
    public async Task AnAtomicIntentIsDecidedAsAWhole()
    {
        var p = Atomic();

        Assert.ThrowsExactly<InvalidOperationException>(() => p.Accept("c1"));
        var accepted = p.AcceptIntent("i1");
        await Assert.That(StateOf(accepted, "c1")).IsEqualTo(ChangeState.Accepted);
        await Assert.That(StateOf(accepted, "c3")).IsEqualTo(ChangeState.Accepted);
        await Assert.That(StateOf(accepted, "c2")).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task OneChangeOfAnAtomicIntentCannotBeRejectedOrReopened()
    {
        var p = Atomic();

        Assert.ThrowsExactly<InvalidOperationException>(() => p.Reject("c1"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.AcceptIntent("i1").Reopen("c1"));
        await Assert.That(p.CanReject("c1", out var reason)).IsFalse();
        await Assert.That(reason).Contains("RejectIntent");
    }

    [Test]
    public async Task OneChangeOfAnAcceptedAtomicIntentCanBeModified()
    {
        var p = Atomic();

        Assert.ThrowsExactly<InvalidOperationException>(() => p.Modify("c1", "Client"));
        var modified = p.AcceptIntent("i1").Modify("c1", "Client");
        await Assert.That(StateOf(modified, "c1")).IsEqualTo(ChangeState.Modified);
        await Assert.That(modified.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Accepted);
    }

    [Test]
    public async Task AnIntentWithOneChangeBehavesTheSameWhateverItsCohesion()
        => await Assert.That(StateOf(Example().Accept("c2").Reject("c2").Accept("c2"), "c2")).IsEqualTo(ChangeState.Accepted);

    [Test]
    public async Task SplitAnAtomicIntent()
    {
        var p = Atomic().Split("i1").Accept("c1");

        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Accepted);
        await Assert.That(StateOf(p, "c3")).IsEqualTo(ChangeState.Pending);
        var i1 = p.GetIntent("i1");
        await Assert.That(i1.Cohesion).IsEqualTo(Cohesion.Divisible);
        await Assert.That(i1.SplitBy).IsNotNull();
        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Partial);
    }

    [Test]
    public async Task SplitRecordsTheMetadata()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1", Comment: "Only the first place");
        await Assert.That(Atomic().Split("i1", metadata).GetIntent("i1").SplitBy).IsEqualTo(metadata);
    }

    [Test]
    public async Task SplittingADivisibleIntentChangesNothing()
    {
        var p = Proposal.FromChanges(Base, [I1 with { Cohesion = Cohesion.Divisible }], [C1, C3]);
        await Assert.That(p.Split("i1")).IsEqualTo(p);
    }

    [Test]
    public async Task ADependencyMustBeAcceptedFirst()
    {
        var p = Dependent();

        Assert.ThrowsExactly<InvalidOperationException>(() => p.AcceptIntent("i1"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Accept("c1"));
        await Assert.That(p.CanAcceptIntent("i1", out var reason)).IsFalse();
        await Assert.That(reason).Contains("i2");
        var accepted = p.AcceptIntent("i2").AcceptIntent("i1");
        await Assert.That(accepted.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Accepted);
    }

    [Test]
    public async Task APartialDependencyIsEnough()
    {
        var p = Proposal.FromChanges(Base, [I1 with { Requires = ["i2"] }, I2 with { Cohesion = Cohesion.Divisible }],
            [C1, C2, new ProposedChange("c3", "i2", 35, 0, " Interest applies.")]);

        var accepted = p.Accept("c2").Reject("c3").AcceptIntent("i1");
        await Assert.That(accepted.GetIntentStatus("i2")).IsEqualTo(IntentStatus.Partial);
        await Assert.That(accepted.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Accepted);
    }

    [Test]
    public async Task ARequiredIntentCannotBeWithdrawnUnderAnAcceptedDependant()
    {
        var p = Dependent().AcceptIntent("i2").AcceptIntent("i1");

        Assert.ThrowsExactly<InvalidOperationException>(() => p.RejectIntent("i2"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.ReopenIntent("i2"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Reject("c2"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Reopen("c2"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Split("i2"));
        await Assert.That(p.CanRejectIntent("i2", out var reason)).IsFalse();
        await Assert.That(reason).Contains("i1");
        await Assert.That(p.CanSplit("i2", out _)).IsFalse();

        var withdrawn = p.RejectIntent("i1").RejectIntent("i2");
        await Assert.That(withdrawn.GetIntentStatus("i2")).IsEqualTo(IntentStatus.Rejected);
    }

    [Test]
    public async Task BlockedByARejectedDependency()
    {
        var p = Dependent().RejectIntent("i2");

        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Blocked);
        Assert.ThrowsExactly<InvalidOperationException>(() => p.AcceptIntent("i1"));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Accept("c1"));
    }

    [Test]
    public async Task BlockedIsTransitive()
    {
        var i3 = new Intent("i3", "Interest") { Requires = ["i1"] };
        var p = Proposal.FromChanges(Base, [I1 with { Requires = ["i2"] }, I2, i3], [C1, C2, C3 with { IntentId = "i3" }]).RejectIntent("i2");

        await Assert.That(p.GetIntentStatus("i3")).IsEqualTo(IntentStatus.Blocked);
    }

    [Test]
    public async Task BlockedByASupersededDependency()
    {
        var p = Proposal.FromChanges(Base, [I1, I2 with { Requires = ["i1"] }, I3],
            [C1 with { ChoiceKey = "party" }, C2, new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" }]).Choose("c4");

        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Superseded);
        await Assert.That(p.GetIntentStatus("i2")).IsEqualTo(IntentStatus.Blocked);
    }

    [Test]
    public void ChoosingAnAlternativeUnderAnAcceptedDependantIsRefused()
    {
        var p = Proposal.FromChanges(Base, [I1, I2 with { Requires = ["i1"] }, I3],
            [C1 with { ChoiceKey = "party" }, C2, new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" }])
            .Choose("c1").AcceptIntent("i2");

        Assert.ThrowsExactly<InvalidOperationException>(() => p.Choose("c4"));
    }

    [Test]
    public void ACycleIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromChanges(Base, [I1 with { Requires = ["i2"] }, I2 with { Requires = ["i1"] }], [C1, C2]));

    [Test]
    public void AnIntentRequiringItselfIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromChanges(Base, [I1 with { Requires = ["i1"] }], [C1]));

    [Test]
    public void ALongerCycleIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base,
            [I1 with { Requires = ["i2"] }, I2 with { Requires = ["i3"] }, I3 with { Requires = ["i1"] }], []));

    [Test]
    public void AnUnknownRequiredIntentIsRejected()
    {
        Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromChanges(Base, [I1 with { Requires = ["i9"] }], [C1]));
        Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromChanges(Base, [I1 with { Requires = [null!] }], [C1]));
    }

    [Test]
    public void UnknownIntentIdsThrowArgumentException()
    {
        var p = Example();

        Assert.ThrowsExactly<ArgumentException>(() => p.AcceptIntent("i9"));
        Assert.ThrowsExactly<ArgumentException>(() => p.CanSplit("i9", out _));
        Assert.ThrowsExactly<ArgumentException>(() => p.GetIntentStatus("i9"));
        Assert.ThrowsExactly<ArgumentNullException>(() => p.RejectIntent(null!));
    }

    [Test]
    public async Task StatusPending()
        => await Assert.That(Atomic().GetIntentStatus("i1")).IsEqualTo(IntentStatus.Pending);

    [Test]
    public async Task StatusAcceptedWithModifiedAndAlreadyAppliedChanges()
    {
        var p = Atomic().AcceptIntent("i1").Modify("c1", "Client").WithState("c3", ChangeState.AlreadyApplied);
        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Accepted);
    }

    [Test]
    public async Task StatusRejected()
        => await Assert.That(Atomic().RejectIntent("i1").GetIntentStatus("i1")).IsEqualTo(IntentStatus.Rejected);

    [Test]
    public async Task StatusPartial()
        => await Assert.That(Atomic().Split("i1").Accept("c1").Reject("c3").GetIntentStatus("i1")).IsEqualTo(IntentStatus.Partial);

    [Test]
    public async Task AStaleChangeCountsAsPending()
        => await Assert.That(Atomic().WithState("c3", ChangeState.Stale).GetIntentStatus("i1")).IsEqualTo(IntentStatus.Pending);

    [Test]
    public async Task AnIntentWithoutChangesIsPending()
        => await Assert.That(Proposal.FromChanges(Base, [I1], []).GetIntentStatus("i1")).IsEqualTo(IntentStatus.Pending);

    [Test]
    public async Task AStaleChangeKeepsAnIntentPartial()
    {
        // i1 is atomic with 14 changes: the first 14 characters of the base, each replaced by its upper case.
        var changes = Enumerable.Range(0, 14).Select(i => new ProposedChange($"c{i + 1}", "i1", i, 1, Base[i].ToString().ToUpperInvariant()));
        var p = Proposal.FromChanges(Base, [I1], changes).AcceptIntent("i1").WithState("c14", ChangeState.Stale);

        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Partial);
        Assert.ThrowsExactly<InvalidOperationException>(() => p.AcceptIntent("i1"));
        var rejected = p.Reject("c14");
        await Assert.That(StateOf(rejected, "c14")).IsEqualTo(ChangeState.Rejected);
        await Assert.That(rejected.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Partial);
    }

    [Test]
    public async Task ChoosingAnIntentsAlternative()
    {
        var p = ProposalDecisionTests.WithChoice().Choose("c4");

        await Assert.That(p.GetIntentStatus("i3")).IsEqualTo(IntentStatus.Accepted);
        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Superseded);
    }

    [Test]
    public async Task ChoosingRefusesToSupersedeOnePlaceOfAnAtomicIntent()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1, I2, I3], [C1 with { ChoiceKey = "party" }, C2, C3, c4]);

        Assert.ThrowsExactly<InvalidOperationException>(() => p.Choose("c4"));
        await Assert.That(p.CanChoose("c4", out var reason)).IsFalse();
        await Assert.That(reason).Contains("i1");
        await Assert.That(StateOf(p.Split("i1").Choose("c4"), "c1")).IsEqualTo(ChangeState.Superseded);
        await Assert.That(StateOf(p.RejectIntent("i1").Choose("c4"), "c1")).IsEqualTo(ChangeState.Rejected);
    }

    [Test]
    public async Task AnAtomicIntentWithAnAlternativeIsAcceptedAfterTheChoice()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1, I2, I3], [C1 with { ChoiceKey = "party" }, C2, C3, c4]);

        Assert.ThrowsExactly<InvalidOperationException>(() => p.AcceptIntent("i1"));
        var accepted = p.Choose("c1").AcceptIntent("i1");
        await Assert.That(accepted.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Accepted);
        await Assert.That(accepted.GetIntentStatus("i3")).IsEqualTo(IntentStatus.Superseded);
    }

    [Test]
    public async Task RejectIntentLeavesSupersededAndAlreadyAppliedChanges()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1 with { Cohesion = Cohesion.Divisible }, I2, I3],
                [C1 with { ChoiceKey = "party" }, C2 with { IntentId = "i1" }, C3, c4])
            .Choose("c4")
            .WithState("c2", ChangeState.AlreadyApplied)
            .RejectIntent("i1");

        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Superseded);
        await Assert.That(StateOf(p, "c2")).IsEqualTo(ChangeState.AlreadyApplied);
        await Assert.That(StateOf(p, "c3")).IsEqualTo(ChangeState.Rejected);
    }

    [Test]
    public async Task RejectIntentRejectsPendingAcceptedModifiedAndStaleChanges()
    {
        var p = Proposal.FromChanges(Base, [I1 with { Cohesion = Cohesion.Divisible }],
                [C1, C2 with { IntentId = "i1" }, C3, new ProposedChange("c5", "i1", 0, 3, "A")])
            .Accept("c1").Modify("c2", "60").WithState("c3", ChangeState.Stale)
            .RejectIntent("i1");

        foreach (var c in p.Changes)
            await Assert.That(c.State).IsEqualTo(ChangeState.Rejected);
        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Rejected);
    }

    [Test]
    public async Task ReopenIntentReopensDecidedChanges()
    {
        var p = Atomic().AcceptIntent("i1").ReopenIntent("i1");
        await Assert.That(p.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Pending);
        await Assert.That(Atomic().RejectIntent("i1").ReopenIntent("i1").GetIntentStatus("i1")).IsEqualTo(IntentStatus.Pending);
    }

    [Test]
    public async Task ReopenIntentOfTheChosenChangeReopensTheGroup()
    {
        var p = ProposalDecisionTests.WithChoice().Choose("c4").ReopenIntent("i3");

        await Assert.That(StateOf(p, "c4")).IsEqualTo(ChangeState.Pending);
        await Assert.That(StateOf(p, "c1")).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task IntentDecisionsStoreTheMetadata()
    {
        var metadata = new DecisionMetadata(Actor: "reviewer-1");
        var p = Atomic().AcceptIntent("i1", metadata);

        await Assert.That(p.GetChange("c1").Decision).IsEqualTo(metadata);
        await Assert.That(p.GetChange("c3").Decision).IsEqualTo(metadata);
    }

    [Test]
    public async Task TheCanMethodsOfIntentsGiveTheExceptionsReasons()
    {
        var p = Dependent().AcceptIntent("i2").AcceptIntent("i1");

        await AssertAgree(() => p.RejectIntent("i2"), p.CanRejectIntent("i2", out var reason), reason);
        await AssertAgree(() => p.ReopenIntent("i2"), p.CanReopenIntent("i2", out reason), reason);
        await AssertAgree(() => p.Split("i2"), p.CanSplit("i2", out reason), reason);
        await AssertAgree(() => Dependent().AcceptIntent("i1"), Dependent().CanAcceptIntent("i1", out reason), reason);
        await Assert.That(p.CanRejectIntent("i1", out reason)).IsTrue();
        await Assert.That(reason).IsNull();

        static async Task AssertAgree(Func<Proposal> act, bool can, string? reason)
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => act());
            await Assert.That(can).IsFalse();
            await Assert.That(reason).IsEqualTo(ex.Message);
        }
    }
}
