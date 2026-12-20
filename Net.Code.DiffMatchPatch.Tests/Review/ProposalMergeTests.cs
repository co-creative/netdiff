#nullable enable

using System;
using System.Linq;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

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

    [Fact]
    public void TwoAgentsProposeDifferentTerms()
    {
        var result = P.Merge(Q(D1, D2));
        var merged = result.Proposal;

        Assert.Equal(["c1", "d1", "c2", "d2"], merged.Changes.Select(c => c.Id));
        var group = Assert.Single(merged.ChoiceGroups);
        Assert.Equal("merge-1", group.Key);
        Assert.Equal(["c1", "d1"], group.ChangeIds.AsEnumerable());
        Assert.Equal(["i1", "i2", "j1", "j2"], merged.Intents.Select(i => i.Id));
        Assert.Empty(result.Duplicates);
        Assert.Equal("p", merged.Id);
        Assert.Equal("The Customer shall pay within 45 days. Interest applies.", merged.Choose("d1").Preview());
    }

    [Fact]
    public void TheSameSuggestionTwice()
    {
        var result = P.Merge(Q(new ProposedChange("d2", "j2", 27, 2, "45")));

        Assert.Equal(["c1", "c2"], result.Proposal.Changes.Select(c => c.Id));
        Assert.Equal("d2", Assert.Single(result.Duplicates).Id);
        Assert.Empty(result.Proposal.ChoiceGroups);
    }

    [Fact]
    public void ADuplicateMayHaveTheSameId()
    {
        var result = P.Merge(Q(new ProposedChange("c2", "j2", 27, 2, "45")));

        Assert.Equal(["c1", "c2"], result.Proposal.Changes.Select(c => c.Id));
        Assert.Single(result.Duplicates);
    }

    [Fact]
    public void DifferentBases()
    {
        var other = Proposal.FromChanges("Another text.", [], []);

        Assert.Throws<ArgumentException>(() => P.Merge(other));
    }

    [Fact]
    public void IdClashes()
    {
        Assert.Throws<ArgumentException>(() => P.Merge(Q(D1 with { Id = "c1", NewText = "X" })));
        Assert.Throws<ArgumentException>(() => P.Merge(Proposal.FromChanges(Base, [ProposalTests.I1], [])));
        Assert.Throws<ArgumentNullException>(() => P.Merge(null!));
    }

    [Fact]
    public void JoiningAnExistingChoiceGroup()
    {
        var p = Proposal.FromChanges(Base, [ProposalTests.I1, ProposalTests.I3], [
            ProposalTests.C1 with { ChoiceKey = "party" },
            new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" },
        ], new ProposalOptions { Id = "p" });

        var merged = p.Merge(Q(D1 with { NewText = "Client" })).Proposal;

        var group = Assert.Single(merged.ChoiceGroups);
        Assert.Equal("party", group.Key);
        Assert.Equal(["c1", "c4", "d1"], group.ChangeIds.AsEnumerable());
    }

    [Fact]
    public void TwoExistingGroupsBecomeOne()
    {
        var p = Proposal.FromChanges(Base, [ProposalTests.I1, ProposalTests.I3], [
            ProposalTests.C1 with { ChoiceKey = "party" },
            new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" },
        ], new ProposalOptions { Id = "p" });
        var q = Q(D1 with { NewText = "Client", ChoiceKey = "party" }, new ProposedChange("d3", "j2", 4, 5, "Payer") { ChoiceKey = "party" });

        var merged = p.Merge(q).Proposal;

        var group = Assert.Single(merged.ChoiceGroups);
        Assert.Equal(["c1", "c4", "d1", "d3"], group.ChangeIds.AsEnumerable());
    }

    [Fact]
    public void AChoiceKeyOfTheOtherProposalThatIsNotInConflictKeepsItsOwnGroup()
    {
        var p = Proposal.FromChanges(Base, [ProposalTests.I1, ProposalTests.I3], [
            ProposalTests.C1 with { ChoiceKey = "k" },
            new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "k" },
        ], new ProposalOptions { Id = "p" });
        var q = Q(new ProposedChange("d1", "j1", 27, 2, "40") { ChoiceKey = "k" }, new ProposedChange("d2", "j2", 27, 2, "50") { ChoiceKey = "k" });

        var merged = p.Merge(q).Proposal;

        Assert.Equal(2, merged.ChoiceGroups.Length);
        Assert.Equal([["c1", "c4"], ["d1", "d2"]], merged.ChoiceGroups.Select(g => g.ChangeIds.ToArray()));
    }

    [Fact]
    public void AcceptedChangesInANewGroupAreReset()
    {
        var p = P.Accept("c1").Accept("c2");
        var q = Q(D1, D2).Accept("d2");

        var merged = p.Merge(q).Proposal;

        Assert.Equal(ChangeState.Pending, merged.GetChange("c1").State);
        Assert.Equal(ChangeState.Accepted, merged.GetChange("c2").State);
        Assert.Equal(ChangeState.Accepted, merged.GetChange("d2").State);
    }

    [Fact]
    public void BriefsAreUnited()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(0, 3)], Preserve = [new PreservePattern("n", @"\d+")] });
        var q = Q(D2).WithBrief(Brief.Empty with { Protect = [new TextRange(0, 3), new TextRange(10, 5)], Scope = [new TextRange(20, 15)] });

        var brief = p.Merge(q).Proposal.Brief;

        Assert.Equal([new TextRange(0, 3), new TextRange(10, 5)], brief.Protect.AsEnumerable());
        Assert.Empty(brief.Scope);
        Assert.Equal("n", Assert.Single(brief.Preserve).Name);
    }

    [Fact]
    public void ScopesAreUnitedWhenBothHaveOne()
    {
        var p = P.WithBrief(Brief.Empty with { Scope = [new TextRange(0, 9)] });
        var q = Q(D2).WithBrief(Brief.Empty with { Scope = [new TextRange(20, 15)] });

        Assert.Equal([new TextRange(0, 9), new TextRange(20, 15)], p.Merge(q).Proposal.Brief.Scope.AsEnumerable());
    }

    [Fact]
    public void UnanchoredEditsOfBothAreKept()
    {
        var p = AnchoringTests.Anchor(new AgentEdit("i1", "Seller", "x"));
        var q = Proposal.FromEdits(AnchoringTests.Base, [new Intent("j1", "y")], [new AgentEdit("j1", "Buyer", "y") { Id = "f1" }]);

        Assert.Equal(["e1", "f1"], p.Merge(q).Proposal.UnanchoredEdits.Select(u => u.Edit.Id));
    }
}
