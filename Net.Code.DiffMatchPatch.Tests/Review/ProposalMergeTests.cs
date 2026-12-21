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
        var p = P.Accept("c1").Accept("c2");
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
}
