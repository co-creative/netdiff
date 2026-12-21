#nullable enable

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class HybridTests
{
    private const string Base = "The Buyer shall pay within 30 days.";
    private const string Target = "The Purchaser shall pay within 45 days!";

    private static Intent I1 => ProposalTests.I1;
    private static Intent I2 => ProposalTests.I2;

    private static Proposal FromText(string target, params AgentEdit[] claims)
        => Proposal.FromText(Base, target, [I1, I2], claims, null, new ProposalOptions { Id = "p" });

    [Test]
    public async Task AnUnclaimedChange()
    {
        var p = FromText(Target, new AgentEdit("i1", "Buyer", "Purchaser"), new AgentEdit("i2", "30", "45"));

        await Assert.That(p.Changes.Select(c => (c.Id, c.IntentId, c.Start, c.Length, c.NewText))).IsEquivalentTo([("c1", "i1", 4, 5, "Purchaser"), ("c2", "i2", 27, 2, "45"), ("c3", null, 34, 1, "!")], CollectionOrdering.Matching);
        await Assert.That(p.Unclaimed.Select(c => c.Id)).IsEquivalentTo(["c3"], CollectionOrdering.Matching);
        await Assert.That(p.UnrealisedClaims).IsEmpty();
    }

    [Test]
    public async Task AnUnrealisedClaim()
    {
        var p = FromText(Target, new AgentEdit("i1", "Buyer", "Purchaser"), new AgentEdit("i2", "30", "60"));

        var unrealised = await Assert.That(p.UnrealisedClaims).HasSingleItem();
        await Assert.That(unrealised.Claim.Id).IsEqualTo("e2");
        await Assert.That(unrealised.Reason).IsEqualTo(UnrealisedClaimReason.NotInTarget);
        await Assert.That(unrealised.AnchorFailure).IsNull();
        await Assert.That(p.Unclaimed.Select(c => c.Id)).IsEquivalentTo(["c2", "c3"], CollectionOrdering.Matching);
        await Assert.That(p.GetChange("c2").NewText).IsEqualTo("45");
        await Assert.That(p.GetChange("c2").IntentId).IsNull();
    }

    [Test]
    public async Task AClaimThatDoesNotAnchor()
    {
        var p = FromText(Target, new AgentEdit("i1", "Seller", "Purchaser"), new AgentEdit("i2", "30", "45"));

        var unrealised = await Assert.That(p.UnrealisedClaims).HasSingleItem();
        await Assert.That(unrealised.Claim.Id).IsEqualTo("e1");
        await Assert.That(unrealised.Reason).IsEqualTo(UnrealisedClaimReason.NotAnchored);
        await Assert.That(unrealised.AnchorFailure).IsEqualTo(UnanchoredReason.NotFound);
        await Assert.That(p.Unclaimed.Select(c => c.Id)).IsEquivalentTo(["c1", "c3"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AClaimOfAnUnknownIntentDoesNotAnchor()
    {
        var p = FromText(Target, new AgentEdit("i9", "Buyer", "Purchaser"));

        var unrealised = await Assert.That(p.UnrealisedClaims).HasSingleItem();
        await Assert.That(unrealised.Reason).IsEqualTo(UnrealisedClaimReason.NotAnchored);
        await Assert.That(unrealised.AnchorFailure).IsEqualTo(UnanchoredReason.UnknownIntent);
    }

    [Test]
    public async Task AnAmbiguousClaimDoesNotAnchor()
    {
        var p = Proposal.FromText("a b a", "a c a", [I1], [new AgentEdit("i1", "a", "x")]);

        var unrealised = await Assert.That(p.UnrealisedClaims).HasSingleItem();
        await Assert.That(unrealised.AnchorFailure).IsEqualTo(UnanchoredReason.Ambiguous);
        await Assert.That(unrealised.Candidates.Select(c => c.Start)).IsEquivalentTo([0, 4], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AClaimWithContextAndAWiderReplace()
    {
        var p = FromText(Target, new AgentEdit("i2", "30 days", "45 days") { Before = "within " });

        await Assert.That(p.GetChange("c2").IntentId).IsEqualTo("i2");
        await Assert.That(p.UnrealisedClaims).IsEmpty();
    }

    [Test]
    public async Task AClaimRealisedByAnInsertionAtTheEdgeOfItsAnchor()
    {
        var p = FromText("The Buyer shall pay within 30 calendar days.", new AgentEdit("i2", "days", "calendar days"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.IntentId, change.Start, change.Length, change.NewText)).IsEqualTo(("i2", 30, 0, "calendar "));
        await Assert.That(p.UnrealisedClaims).IsEmpty();
    }

    [Test]
    public async Task AClaimForEveryOccurrence()
    {
        var p = Proposal.FromText("a b a", "x b x", [I1], [new AgentEdit("i1", "a", "x") { Occurrence = Occurrence.All }]);

        foreach (var c in p.Changes)
            await Assert.That(c.IntentId).IsEqualTo("i1");
        await Assert.That(p.Changes.Length).IsEqualTo(2);
        await Assert.That(p.Unclaimed).IsEmpty();
    }

    [Test]
    public async Task AClaimRealisedAtOnlySomeOfItsPlacesIsUnrealised()
    {
        var p = Proposal.FromText("a b a", "x b a", [I1], [new AgentEdit("i1", "a", "x") { Occurrence = Occurrence.All }]);

        await Assert.That((await Assert.That(p.Changes).HasSingleItem()).IntentId).IsEqualTo("i1");
        await Assert.That((await Assert.That(p.UnrealisedClaims).HasSingleItem()).Reason).IsEqualTo(UnrealisedClaimReason.NotInTarget);
    }

    [Test]
    public async Task TheGranularityIsWordByDefault()
    {
        var word = Proposal.FromText("pay within abcde days", "pay within aXcYe days", [], []);
        var character = Proposal.FromText("pay within abcde days", "pay within aXcYe days", [], [], new HybridOptions { Granularity = DiffGranularity.Character });

        await Assert.That((word.Base.Substring((await Assert.That(word.Changes).HasSingleItem()).Start, word.Changes[0].Length), word.Changes[0].NewText)).IsEqualTo(("abcde", "aXcYe"));
        await Assert.That(character.Changes.Length).IsEqualTo(2);
    }

    [Test]
    public async Task AcceptingEveryChangeRendersTheTarget()
    {
        var rnd = new Random(5);
        for (var i = 0; i < 300; i++)
        {
            var baseText = RandomText(rnd, rnd.Next(30));
            var target = RandomText(rnd, rnd.Next(30));
            var granularity = (DiffGranularity)rnd.Next(3);
            var p = Proposal.FromText(baseText, target, [I1], [], new HybridOptions { Granularity = granularity });

            await Assert.That(p.Preview()).IsEqualTo(target);
            await Assert.That(p.Apply()).IsEqualTo(baseText);
            await Assert.That(p.Unclaimed.Length).IsEqualTo(p.Changes.Length);
        }
    }

    [Test]
    public async Task HybridProposalsKeepAnAttributedBase()
    {
        var round1 = ProposalTests.Example(new ProposalOptions { Id = "p" }).Accept("c1").Render(PendingPolicy.AsBase);

        var q = Proposal.FromText(round1, "The Purchaser shall pay within 60 days.", [I2], [new AgentEdit("i2", "30", "60")], null, new ProposalOptions { Id = "q" });
        var rendered = q.AcceptIntent("i2").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Text).IsEqualTo("The Purchaser shall pay within 60 days.");
        await Assert.That(rendered.Spans.Single(s => s.Start == 4).Origin).IsEqualTo(new ChangeOrigin("p", "c1", "i1", ChangeState.Accepted, null));
    }

    [Test]
    public void ArgumentsAreValidated()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromText((string)null!, "", [], []));
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromText("", null!, [], []));
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromText("", "", null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromText("", "", [], null!));
        Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromText("", "", [], [null!]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new HybridOptions { Granularity = (DiffGranularity)7 });
        Assert.ThrowsExactly<ArgumentNullException>(() => new HybridOptions { Anchoring = null! });
    }

    private static string RandomText(Random rnd, int length)
    {
        var sb = new StringBuilder(length);
        for (var i = 0; i < length; i++)
            sb.Append("ab c\n."[rnd.Next(6)]);
        return sb.ToString();
    }
}
