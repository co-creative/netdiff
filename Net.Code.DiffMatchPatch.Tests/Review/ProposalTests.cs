#nullable enable

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ProposalTests
{
    internal const string Base = "The Buyer shall pay within 30 days.";

    internal static Intent I1 => new("i1", "Use the defined term Purchaser");
    internal static Intent I2 => new("i2", "Extend the payment term");
    internal static Intent I3 => new("i3", "Use the term Customer");
    internal static ProposedChange C1 => new("c1", "i1", 4, 5, "Purchaser");
    internal static ProposedChange C2 => new("c2", "i2", 27, 2, "45");

    internal static Proposal Example(ProposalOptions? options = null)
        => Proposal.FromChanges(Base, [I1, I2], [C1, C2], options);

    [Fact]
    public void CreateAProposal()
    {
        var p = Proposal.FromChanges(Base, [I1, I2], [C2, C1]);

        Assert.Equal(Base, p.Base);
        Assert.Equal(["c1", "c2"], p.Changes.Select(c => c.Id));
        Assert.All(p.Changes, c => Assert.Equal(ChangeState.Pending, c.State));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Base))).ToLowerInvariant(), p.BaseHash);
        Assert.Equal(["i1", "i2"], p.Intents.Select(i => i.Id));
        Assert.Empty(p.ChoiceGroups);
    }

    [Fact]
    public void TheBaseHashOfTheEmptyTextIsTheSha256OfNoBytes()
        => Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", Proposal.FromChanges("", [], []).BaseHash);

    [Fact]
    public void TwoChangesWithOneIdAreRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1, I2], [C1, C2 with { Id = "c1" }]));

    [Fact]
    public void TwoIntentsWithOneIdAreRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1, I2 with { Id = "i1" }], [C1]));

    [Fact]
    public void AChangeOfAnUnknownIntentIsRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, C2]));

    [Fact]
    public void AChangeWithoutIntentIsAllowed()
    {
        var p = Proposal.FromChanges(Base, [], [C1 with { IntentId = null }]);
        Assert.Null(Assert.Single(p.Changes).IntentId);
    }

    [Fact]
    public void AChangeOutsideTheBaseIsRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [new ProposedChange("c1", "i1", 34, 2, "!")]));

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => Proposal.FromChanges((string)null!, [I1], [C1]));
        Assert.Throws<ArgumentNullException>(() => Proposal.FromChanges(Base, null!, [C1]));
        Assert.Throws<ArgumentNullException>(() => Proposal.FromChanges(Base, [I1], null!));
        Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1, null!], [C1]));
        Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, null!]));
    }

    [Fact]
    public void InvalidChangesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new ProposedChange("", "i1", 4, 5, "Purchaser"));
        Assert.Throws<ArgumentNullException>(() => new ProposedChange(null!, "i1", 4, 5, "Purchaser"));
        Assert.Throws<ArgumentException>(() => new ProposedChange("c1", "", 4, 5, "Purchaser"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProposedChange("c1", "i1", -1, 5, "Purchaser"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProposedChange("c1", "i1", 4, -1, "Purchaser"));
        Assert.Throws<ArgumentNullException>(() => new ProposedChange("c1", "i1", 4, 5, null!));
        Assert.Throws<ArgumentException>(() => C1 with { ChoiceKey = "" });
    }

    [Fact]
    public void OverlappingChangesAreRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, new ProposedChange("c5", "i1", 6, 5, "X")]));

    [Fact]
    public void AnInsertionInsideAnotherChangeIsRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, new ProposedChange("c5", "i1", 6, 0, "X")]));

    [Fact]
    public void TwoInsertionsAtOneOffsetAreRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1, I2],
            [new ProposedChange("c1", "i1", 4, 0, "new "), new ProposedChange("c2", "i2", 4, 0, "old ")]));

    [Fact]
    public void TwoInsertionsAtOneOffsetWithACommonChoiceKeyFormAChoiceGroup()
    {
        var p = Proposal.FromChanges(Base, [I1, I2],
            [new ProposedChange("c1", "i1", 4, 0, "new ") { ChoiceKey = "k" }, new ProposedChange("c2", "i2", 4, 0, "old ") { ChoiceKey = "k" }]);
        Assert.Equal<string>(["c1", "c2"], Assert.Single(p.ChoiceGroups).ChangeIds);
    }

    [Fact]
    public void AlternativesFormAChoiceGroup()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1, I2, I3], [C1 with { ChoiceKey = "party" }, C2, c4]);

        var group = Assert.Single(p.ChoiceGroups);
        Assert.Equal("party", group.Key);
        Assert.Equal<string>(["c1", "c4"], group.ChangeIds);
    }

    [Fact]
    public void AChoiceGroupNeedsTwoChanges()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1, I2], [C1 with { ChoiceKey = "party" }, C2]));

    [Fact]
    public void AChangeOverlappingAGroupMemberThatIsNotItsNeighbourIsRejected()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1],
            [
                new ProposedChange("a", "i1", 0, 10, "A") { ChoiceKey = "g" },
                new ProposedChange("b", "i1", 2, 1, "B") { ChoiceKey = "g" },
                new ProposedChange("c", "i1", 5, 1, "C"),
            ]));

    [Fact]
    public void ChangesOfDifferentChoiceGroupsMustNotOverlap()
        => Assert.Throws<ArgumentException>(() => Proposal.FromChanges(Base, [I1],
            [
                new ProposedChange("a", "i1", 0, 3, "A") { ChoiceKey = "g" },
                new ProposedChange("b", "i1", 0, 3, "B") { ChoiceKey = "g" },
                new ProposedChange("c", "i1", 2, 3, "C") { ChoiceKey = "h" },
                new ProposedChange("d", "i1", 2, 3, "D") { ChoiceKey = "h" },
            ]));

    [Fact]
    public void TouchingChangesAreAllowedAndAnInsertionComesBeforeAChangeAtTheSameStart()
    {
        var p = Proposal.FromChanges("abc", [],
            [new ProposedChange("y", null, 1, 1, "Y"), new ProposedChange("x", null, 1, 0, "X"), new ProposedChange("z", null, 2, 1, "Z")]);
        Assert.Equal(["x", "y", "z"], p.Changes.Select(c => c.Id));
    }

    [Fact]
    public void AnInsertionAtTheEndOfAChangeIsAllowed()
    {
        var p = Proposal.FromChanges("abc", [], [new ProposedChange("x", null, 1, 0, "X"), new ProposedChange("y", null, 0, 1, "Y")]);
        Assert.Equal(["y", "x"], p.Changes.Select(c => c.Id));
    }

    [Fact]
    public void ProposalsWithTheSameIdAndChangesAreEqual()
    {
        var options = new ProposalOptions { Id = "p1" };
        var p = Example(options);
        var q = Example(options);

        Assert.Equal("p1", p.Id);
        Assert.Equal(p, q);
        Assert.Equal(p.GetHashCode(), q.GetHashCode());
        Assert.Equal(["c1", "c2"], q.Changes.Select(c => c.Id));
    }

    [Fact]
    public void WithoutAnIdAProposalGetsANewGuid()
    {
        var p = Example();
        var q = Example();

        Assert.Matches("^[0-9a-f]{32}$", p.Id);
        Assert.NotEqual(p.Id, q.Id);
        Assert.NotEqual(p, q);
    }

    [Fact]
    public void AnEmptyProposalIdIsRejected()
        => Assert.Throws<ArgumentException>(() => new ProposalOptions { Id = "" });

    [Fact]
    public void ChangesAndIntentsCanBeLookedUpById()
    {
        var p = Example();

        Assert.Equal(C2, p.GetChange("c2"));
        Assert.Equal(I1, p.GetIntent("i1"));
        Assert.Throws<ArgumentException>(() => p.GetChange("c9"));
        Assert.Throws<ArgumentException>(() => p.GetIntent("i9"));
    }

    [Fact]
    public void IntentsWithEqualRequiresAreEqual()
        => Assert.Equal(I1 with { Requires = ["i2"] }, I1 with { Requires = ["i2"] });

    [Fact]
    public void DecisionMetadataWithEqualPropertiesIsEqual()
    {
        var a = new DecisionMetadata(Actor: "reviewer-1") { Properties = System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("k", "v") };
        var b = new DecisionMetadata(Actor: "reviewer-1") { Properties = System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("k", "v") };
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, new DecisionMetadata(Actor: "reviewer-1"));
    }
}
