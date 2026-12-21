#nullable enable

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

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

    [Test]
    public async Task CreateAProposal()
    {
        var p = Proposal.FromChanges(Base, [I1, I2], [C2, C1]);

        await Assert.That(p.Base).IsEqualTo(Base);
        await Assert.That(p.Changes.Select(c => c.Id)).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);
        foreach (var c in p.Changes)
            await Assert.That(c.State).IsEqualTo(ChangeState.Pending);
        await Assert.That(p.BaseHash).IsEqualTo(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Base))).ToLowerInvariant());
        await Assert.That(p.Intents.Select(i => i.Id)).IsEquivalentTo(["i1", "i2"], CollectionOrdering.Matching);
        await Assert.That(p.ChoiceGroups).IsEmpty();
    }

    [Test]
    public async Task TheBaseHashOfTheEmptyTextIsTheSha256OfNoBytes()
        => await Assert.That(Proposal.FromChanges("", [], []).BaseHash).IsEqualTo("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");

    [Test]
    public void TwoChangesWithOneIdAreRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromChanges(Base, [I1, I2], [C1, C2 with { Id = "c1" }]));

    [Test]
    public void TwoIntentsWithOneIdAreRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromChanges(Base, [I1, I2 with { Id = "i1" }], [C1]));

    [Test]
    public void AChangeOfAnUnknownIntentIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, C2]));

    [Test]
    public async Task AChangeWithoutIntentIsAllowed()
    {
        var p = Proposal.FromChanges(Base, [], [C1 with { IntentId = null }]);
        await Assert.That((await Assert.That(p.Changes).HasSingleItem()).IntentId).IsNull();
    }

    [Test]
    public void AChangeOutsideTheBaseIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [new ProposedChange("c1", "i1", 34, 2, "!")]));

    [Test]
    public void NullArgumentsAreRejected()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromChanges((string)null!, [I1], [C1]));
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromChanges(Base, null!, [C1]));
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromChanges(Base, [I1], null!));
        Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1, null!], [C1]));
        Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, null!]));
    }

    [Test]
    public void InvalidChangesAreRejected()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new ProposedChange("", "i1", 4, 5, "Purchaser"));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ProposedChange(null!, "i1", 4, 5, "Purchaser"));
        Assert.ThrowsExactly<ArgumentException>(() => new ProposedChange("c1", "", 4, 5, "Purchaser"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProposedChange("c1", "i1", -1, 5, "Purchaser"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProposedChange("c1", "i1", 4, -1, "Purchaser"));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ProposedChange("c1", "i1", 4, 5, null!));
        Assert.ThrowsExactly<ArgumentException>(() => _ = C1 with { ChoiceKey = "" });
    }

    [Test]
    public void OverlappingChangesAreRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, new ProposedChange("c5", "i1", 6, 5, "X")]));

    [Test]
    public void AnInsertionInsideAnotherChangeIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1], [C1, new ProposedChange("c5", "i1", 6, 0, "X")]));

    [Test]
    public void TwoInsertionsAtOneOffsetAreRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1, I2],
            [new ProposedChange("c1", "i1", 4, 0, "new "), new ProposedChange("c2", "i2", 4, 0, "old ")]));

    [Test]
    public async Task TwoInsertionsAtOneOffsetWithACommonChoiceKeyFormAChoiceGroup()
    {
        var p = Proposal.FromChanges(Base, [I1, I2],
            [new ProposedChange("c1", "i1", 4, 0, "new ") { ChoiceKey = "k" }, new ProposedChange("c2", "i2", 4, 0, "old ") { ChoiceKey = "k" }]);
        await Assert.That((await Assert.That(p.ChoiceGroups).HasSingleItem()).ChangeIds).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AlternativesFormAChoiceGroup()
    {
        var c4 = new ProposedChange("c4", "i3", 4, 5, "Customer") { ChoiceKey = "party" };
        var p = Proposal.FromChanges(Base, [I1, I2, I3], [C1 with { ChoiceKey = "party" }, C2, c4]);

        var group = await Assert.That(p.ChoiceGroups).HasSingleItem();
        await Assert.That(group.Key).IsEqualTo("party");
        await Assert.That(group.ChangeIds).IsEquivalentTo(["c1", "c4"], CollectionOrdering.Matching);
    }

    [Test]
    public void AChoiceGroupNeedsTwoChanges()
        => Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromChanges(Base, [I1, I2], [C1 with { ChoiceKey = "party" }, C2]));

    [Test]
    public void AChangeOverlappingAGroupMemberThatIsNotItsNeighbourIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1],
            [
                new ProposedChange("a", "i1", 0, 10, "A") { ChoiceKey = "g" },
                new ProposedChange("b", "i1", 2, 1, "B") { ChoiceKey = "g" },
                new ProposedChange("c", "i1", 5, 1, "C"),
            ]));

    [Test]
    public void ChangesOfDifferentChoiceGroupsMustNotOverlap()
        => Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromChanges(Base, [I1],
            [
                new ProposedChange("a", "i1", 0, 3, "A") { ChoiceKey = "g" },
                new ProposedChange("b", "i1", 0, 3, "B") { ChoiceKey = "g" },
                new ProposedChange("c", "i1", 2, 3, "C") { ChoiceKey = "h" },
                new ProposedChange("d", "i1", 2, 3, "D") { ChoiceKey = "h" },
            ]));

    [Test]
    public async Task TouchingChangesAreAllowedAndAnInsertionComesBeforeAChangeAtTheSameStart()
    {
        var p = Proposal.FromChanges("abc", [],
            [new ProposedChange("y", null, 1, 1, "Y"), new ProposedChange("x", null, 1, 0, "X"), new ProposedChange("z", null, 2, 1, "Z")]);
        await Assert.That(p.Changes.Select(c => c.Id)).IsEquivalentTo(["x", "y", "z"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AnInsertionAtTheEndOfAChangeIsAllowed()
    {
        var p = Proposal.FromChanges("abc", [], [new ProposedChange("x", null, 1, 0, "X"), new ProposedChange("y", null, 0, 1, "Y")]);
        await Assert.That(p.Changes.Select(c => c.Id)).IsEquivalentTo(["y", "x"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ProposalsWithTheSameIdAndChangesAreEqual()
    {
        var options = new ProposalOptions { Id = "p1" };
        var p = Example(options);
        var q = Example(options);

        await Assert.That(p.Id).IsEqualTo("p1");
        await Assert.That(q).IsEqualTo(p);
        await Assert.That(q.GetHashCode()).IsEqualTo(p.GetHashCode());
        await Assert.That(q.Changes.Select(c => c.Id)).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task WithoutAnIdAProposalGetsANewGuid()
    {
        var p = Example();
        var q = Example();

        await Assert.That(p.Id).Matches("^[0-9a-f]{32}$");
        await Assert.That(q.Id).IsNotEqualTo(p.Id);
        await Assert.That(q).IsNotEqualTo(p);
    }

    [Test]
    public void AnEmptyProposalIdIsRejected()
        => Assert.ThrowsExactly<ArgumentException>(() => new ProposalOptions { Id = "" });

    [Test]
    public async Task ChangesAndIntentsCanBeLookedUpById()
    {
        var p = Example();

        await Assert.That(p.GetChange("c2")).IsEqualTo(C2);
        await Assert.That(p.GetIntent("i1")).IsEqualTo(I1);
        Assert.ThrowsExactly<ArgumentException>(() => p.GetChange("c9"));
        Assert.ThrowsExactly<ArgumentException>(() => p.GetIntent("i9"));
    }

    [Test]
    public async Task IntentsWithEqualRequiresAreEqual()
        => await Assert.That(I1 with { Requires = ["i2"] }).IsEqualTo(I1 with { Requires = ["i2"] });

    [Test]
    public async Task DecisionMetadataWithEqualPropertiesIsEqual()
    {
        var a = new DecisionMetadata(Actor: "reviewer-1") { Properties = System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("k", "v") };
        var b = new DecisionMetadata(Actor: "reviewer-1") { Properties = System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("k", "v") };
        await Assert.That(b).IsEqualTo(a);
        await Assert.That(b.GetHashCode()).IsEqualTo(a.GetHashCode());
        await Assert.That(new DecisionMetadata(Actor: "reviewer-1")).IsNotEqualTo(a);
    }
}
