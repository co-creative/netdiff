#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ProposalMergeTests
{
    private const string Base = ProposalTests.Base;

    private static Proposal P => ProposalTests.Example(new ProposalOptions { Id = "p" });

    private static Intent J1 => new("j1", "Use the term Customer");
    private static Intent J2 => new("j2", "Add interest");

    private static Proposal Q(params ProposedChange[] changes)
        => Proposal.FromChanges(Base, [J1, J2], changes, new ProposalOptions { Id = "q" });

    private static ProposedChange D1 => new("d1", "j1", 4, 5, "Customer");
    private static ProposedChange D2 => new("d2", "j2", 35, 0, " Interest applies.");

    [Test]
    public async Task TwoAgentsProposeDifferentTerms()
    {
        var result = P.Merge(Q(D1, D2));
        var merged = result.Proposal;

        await Assert.That(merged.Changes.Select(c => c.Id)).IsEquivalentTo(["c1", "d1", "c2", "d2"], CollectionOrdering.Matching);
        var group = await Assert.That(merged.ChoiceGroups).HasSingleItem();
        await Assert.That(group.Key).IsEqualTo("merge-1");
        await Assert.That(group.ChangeIds.AsEnumerable()).IsEquivalentTo(["c1", "d1"], CollectionOrdering.Matching);
        await Assert.That(merged.Intents.Select(i => i.Id)).IsEquivalentTo(["i1", "i2", "j1", "j2"], CollectionOrdering.Matching);
        await Assert.That(result.Duplicates).IsEmpty();
        await Assert.That(merged.Id).IsEqualTo("p");
        await Assert.That(merged.Choose("d1").Preview()).IsEqualTo("The Customer shall pay within 45 days. Interest applies.");
    }

    [Test]
    public async Task TheSameSuggestionTwice()
    {
        var result = P.Merge(Q(new ProposedChange("d2", "j2", 27, 2, "45")));

        await Assert.That(result.Proposal.Changes.Select(c => c.Id)).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);
        await Assert.That((await Assert.That(result.Duplicates).HasSingleItem()).Id).IsEqualTo("d2");
        await Assert.That(result.Proposal.ChoiceGroups).IsEmpty();
    }

    [Test]
    public async Task ADuplicateMayHaveTheSameId()
    {
        var result = P.Merge(Q(new ProposedChange("c2", "j2", 27, 2, "45")));

        await Assert.That(result.Proposal.Changes.Select(c => c.Id)).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);
        await Assert.That(result.Duplicates).HasSingleItem();
    }

    [Test]
    public void DifferentBases()
    {
        var other = Proposal.FromChanges("Another text.", [], []);

        Assert.ThrowsExactly<ArgumentException>(() => P.Merge(other));
    }

    [Test]
    public void IdClashes()
    {
        Assert.ThrowsExactly<ArgumentException>(() => _ = P.Merge(Q(D1 with { Id = "c1", NewText = "X" })));
        Assert.ThrowsExactly<ArgumentException>(() => P.Merge(Proposal.FromChanges(Base, [ProposalTests.I1], [])));
        Assert.ThrowsExactly<ArgumentNullException>(() => P.Merge(null!));
    }

    [Test]
    public async Task JoiningAnExistingChoiceGroup()
    {
        var p = Proposal.FromChanges(Base, [ProposalTests.I1, ProposalTests.I3], [
            ProposalTests.C1 with { ChoiceKey = "party" },
            new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" },
        ], new ProposalOptions { Id = "p" });

        var merged = p.Merge(Q(D1 with { NewText = "Client" })).Proposal;

        var group = await Assert.That(merged.ChoiceGroups).HasSingleItem();
        await Assert.That(group.Key).IsEqualTo("party");
        await Assert.That(group.ChangeIds.AsEnumerable()).IsEquivalentTo(["c1", "c4", "d1"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task TwoExistingGroupsBecomeOne()
    {
        var p = Proposal.FromChanges(Base, [ProposalTests.I1, ProposalTests.I3], [
            ProposalTests.C1 with { ChoiceKey = "party" },
            new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" },
        ], new ProposalOptions { Id = "p" });
        var q = Q(D1 with { NewText = "Client", ChoiceKey = "party" }, new ProposedChange("d3", "j2", 4, 5, "Payer") { ChoiceKey = "party" });

        var merged = p.Merge(q).Proposal;

        var group = await Assert.That(merged.ChoiceGroups).HasSingleItem();
        await Assert.That(group.ChangeIds.AsEnumerable()).IsEquivalentTo(["c1", "c4", "d1", "d3"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AChoiceKeyOfTheOtherProposalThatIsNotInConflictKeepsItsOwnGroup()
    {
        var p = Proposal.FromChanges(Base, [ProposalTests.I1, ProposalTests.I3], [
            ProposalTests.C1 with { ChoiceKey = "k" },
            new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "k" },
        ], new ProposalOptions { Id = "p" });
        var q = Q(new ProposedChange("d1", "j1", 27, 2, "40") { ChoiceKey = "k" }, new ProposedChange("d2", "j2", 27, 2, "50") { ChoiceKey = "k" });

        var merged = p.Merge(q).Proposal;

        await Assert.That(merged.ChoiceGroups.Length).IsEqualTo(2);
        await Assert.That(merged.ChoiceGroups.Select(g => string.Join(",", g.ChangeIds))).IsEquivalentTo(["c1,c4", "d1,d2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AcceptedChangesInANewGroupAreReset()
    {
        var p = P.Accept("c1").Accept("c1").Accept("c2");
        var q = Q(D1, D2).Accept("d2");

        var merged = p.Merge(q).Proposal;

        await Assert.That(merged.GetChange("c1").State).IsEqualTo(ChangeState.Pending);
        await Assert.That(merged.GetChange("c2").State).IsEqualTo(ChangeState.Accepted);
        await Assert.That(merged.GetChange("d2").State).IsEqualTo(ChangeState.Accepted);
    }

    [Test]
    public async Task BriefsAreUnited()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(0, 3)], Preserve = [new PreservePattern("n", @"\d+")] });
        var q = Q(D2).WithBrief(Brief.Empty with { Protect = [new TextRange(0, 3), new TextRange(10, 5)], Scope = [new TextRange(20, 15)] });

        var brief = p.Merge(q).Proposal.Brief;

        await Assert.That(brief.Protect.AsEnumerable()).IsEquivalentTo([new TextRange(0, 3), new TextRange(10, 5)], CollectionOrdering.Matching);
        await Assert.That(brief.Scope).IsEmpty();
        await Assert.That((await Assert.That(brief.Preserve).HasSingleItem()).Name).IsEqualTo("n");
    }

    [Test]
    public async Task ScopesAreUnitedWhenBothHaveOne()
    {
        var p = P.WithBrief(Brief.Empty with { Scope = [new TextRange(0, 9)] });
        var q = Q(D2).WithBrief(Brief.Empty with { Scope = [new TextRange(20, 15)] });

        await Assert.That(p.Merge(q).Proposal.Brief.Scope.AsEnumerable()).IsEquivalentTo([new TextRange(0, 9), new TextRange(20, 15)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task UnanchoredEditsOfBothAreKept()
    {
        var p = AnchoringTests.Anchor(new AgentEdit("i1", "Seller", "x"));
        var q = Proposal.FromEdits(AnchoringTests.Base, [new Intent("j1", "y")], [new AgentEdit("j1", "Buyer", "y") { Id = "f1" }]);

        await Assert.That(p.Merge(q).Proposal.UnanchoredEdits.Select(u => u.Edit.Id!)).IsEquivalentTo(["e1", "f1"], CollectionOrdering.Matching);
    }

    private static Proposal Answer(string id, params AgentEdit[] edits)
        => Proposal.FromEdits(AnchoringTests.Base, [AnchoringTests.I1, AnchoringTests.I2 with { Requires = ["i1"] }], edits, null, new ProposalOptions { Id = id });

    [Test]
    public async Task TwoAnswersMergeWithAPrefix()
    {
        var first = Answer("p", new AgentEdit("i1", "The Buyer shall", "The Purchaser shall"), new AgentEdit("i2", "30", "45"), new AgentEdit("i1", "Buyer", "Purchaser"));
        var second = Answer("q", new AgentEdit("i1", "The Buyer shall", "The Customer shall"), new AgentEdit("i2", "30", "45"), new AgentEdit("i1", "Buyer", "Customer")).Accept("c1").Accept("c2");

        Assert.ThrowsExactly<ArgumentException>(() => first.Merge(second));
        var result = first.Merge(second.WithIdPrefix("b-"));
        var merged = result.Proposal;

        await Assert.That(merged.Intents.Select(i => i.Id)).IsEquivalentTo(["i1", "i2", "b-i1", "b-i2"], CollectionOrdering.Matching);
        await Assert.That(merged.GetIntent("b-i2").Requires.AsEnumerable()).IsEquivalentTo(["b-i1"], CollectionOrdering.Matching);
        await Assert.That(merged.Changes.Select(c => c.Id)).IsEquivalentTo(["c1", "b-c1", "c2"], CollectionOrdering.Matching);
        await Assert.That(result.Duplicates.Select(c => (c.Id, c.State))).IsEquivalentTo([("b-c2", ChangeState.Accepted)], CollectionOrdering.Matching);
        await Assert.That(merged.GetChange("b-c1").Origin!.EditId).IsEqualTo("b-e1");
        await Assert.That(merged.Choose("b-c1").Apply()).StartsWith("The Customer shall");

        // Each agent corrects its own edit.
        await Assert.That(merged.UnanchoredEdits.Select(u => u.Edit.Id!)).IsEquivalentTo(["e3", "b-e3"], CollectionOrdering.Matching);
        await Assert.That(merged.AnchorReport.ToFeedback()).Contains("Edit b-e3:");
        var corrected = merged.Reanchor([new AgentEdit("b-i1", "Buyer", "Customer") { Id = "b-e3", After = " may" }]);
        await Assert.That(corrected.UnanchoredEdits.Select(u => u.Edit.Id!)).IsEquivalentTo(["e3"], CollectionOrdering.Matching);
        await Assert.That(corrected.Changes[^1].IntentId).IsEqualTo("b-i1");
    }

    [Test]
    public void UnanchoredEditsOfOneIdClash()
    {
        var mine = Proposal.FromEdits(Base, [ProposalTests.I1], [new AgentEdit("i1", "Seller", "X")]);
        var theirs = Proposal.FromEdits(Base, [J1], [new AgentEdit("j1", "Vendor", "Y")]);

        Assert.ThrowsExactly<ArgumentException>(() => mine.Merge(theirs));
    }

    [Test]
    public async Task AnEditThatOverlapsADuplicateNamesTheChangeThatIsKept()
    {
        var mine = Answer("p", new AgentEdit("i1", "will", "x"), new AgentEdit("i2", "30", "45"));
        var theirs = Answer("q", new AgentEdit("i2", "30", "45"), new AgentEdit("i1", "within 30 days", "in a month"));

        var merged = mine.Merge(theirs.WithIdPrefix("b-")).Proposal;

        await Assert.That(merged.UnanchoredEdits.Single(u => u.Edit.Id == "b-e2").OverlapsChangeId).IsEqualTo("c1");
    }

    [Test]
    public async Task APrefixKeepsTheRestOfTheProposal()
    {
        var p = Proposal.FromText(
                "The Buyer pays 30. Notice: 30.",
                "The Customer pays 45. Notice: 60.",
                [new Intent("i1", "Rename") { Within = [new RegionAnchor("The Buyer"), new RegionAnchor("Clause")] }],
                [new AgentEdit("i1", "Buyer", "Customer"), new AgentEdit("i1", "Notice: 30", "Notice: 90")],
                proposalOptions: new ProposalOptions { Id = "p" })
            .Modify("c1", "Client", new DecisionMetadata("ann"));

        var q = p.WithIdPrefix("b-");

        await Assert.That(q.Id).IsEqualTo("p");
        await Assert.That(q.Changes.AsEnumerable()).IsEquivalentTo(p.Changes.Select(c => c with { Id = "b-" + c.Id, IntentId = c.IntentId is null ? null : "b-" + c.IntentId }), CollectionOrdering.Matching);
        await Assert.That(q.Preview()).IsEqualTo(p.Preview());
        await Assert.That(q.Unclaimed.Select(c => c.Id)).IsEquivalentTo(p.Unclaimed.Select(c => "b-" + c.Id), CollectionOrdering.Matching);
        await Assert.That(q.Unclaimed).IsNotEmpty();
        await Assert.That(q.UnrealisedClaims.Select(u => (u.Claim.Id!, u.Claim.IntentId))).IsEquivalentTo([("b-e2", "b-i1")], CollectionOrdering.Matching);
        await Assert.That(q.GetIntentRegions("b-i1").AsEnumerable()).IsEquivalentTo(p.GetIntentRegions("i1").AsEnumerable(), CollectionOrdering.Matching);
        await Assert.That(q.UnanchoredRegions.Single().IntentId).IsEqualTo("b-i1");
        await Assert.That(ProposalJson.Deserialize(ProposalJson.Serialize(q))).IsEqualTo(q);
    }

    [Test]
    public async Task APrefixIsSetBeforeChoiceKeysToo()
    {
        var p = Answer("p", new AgentEdit("i1", "30", "45") { ChoiceKey = "term" }, new AgentEdit("i2", "30", "60") { ChoiceKey = "term" }, new AgentEdit("i2", "31", "90") { ChoiceKey = "term" });

        var q = p.WithIdPrefix("b-");

        await Assert.That(q.ChoiceGroups.Single().Key).IsEqualTo("b-term");
        await Assert.That(q.UnanchoredEdits.Single().Edit.ChoiceKey).IsEqualTo("b-term");
    }

    [Test]
    public void APrefixIsNotEmpty()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => P.WithIdPrefix(null!));
        Assert.ThrowsExactly<ArgumentException>(() => P.WithIdPrefix(""));
    }
}
