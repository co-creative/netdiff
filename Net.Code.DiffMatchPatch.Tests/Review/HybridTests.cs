#nullable enable

using System;
using System.Linq;
using System.Text;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class HybridTests
{
    private const string Base = "The Buyer shall pay within 30 days.";
    private const string Target = "The Purchaser shall pay within 45 days!";

    private static Intent I1 => ProposalTests.I1;
    private static Intent I2 => ProposalTests.I2;

    private static Proposal FromText(string target, params AgentEdit[] claims)
        => Proposal.FromText(Base, target, [I1, I2], claims, null, new ProposalOptions { Id = "p" });

    [Fact]
    public void AnUnclaimedChange()
    {
        var p = FromText(Target, new AgentEdit("i1", "Buyer", "Purchaser"), new AgentEdit("i2", "30", "45"));

        Assert.Equal(
            [("c1", "i1", 4, 5, "Purchaser"), ("c2", "i2", 27, 2, "45"), ("c3", null, 34, 1, "!")],
            p.Changes.Select(c => (c.Id, c.IntentId, c.Start, c.Length, c.NewText)));
        Assert.Equal(["c3"], p.Unclaimed.Select(c => c.Id));
        Assert.Empty(p.UnrealisedClaims);
    }

    [Fact]
    public void AnUnrealisedClaim()
    {
        var p = FromText(Target, new AgentEdit("i1", "Buyer", "Purchaser"), new AgentEdit("i2", "30", "60"));

        var unrealised = Assert.Single(p.UnrealisedClaims);
        Assert.Equal("e2", unrealised.Claim.Id);
        Assert.Equal(UnrealisedClaimReason.NotInTarget, unrealised.Reason);
        Assert.Null(unrealised.AnchorFailure);
        Assert.Equal(["c2", "c3"], p.Unclaimed.Select(c => c.Id));
        Assert.Equal("45", p.GetChange("c2").NewText);
        Assert.Null(p.GetChange("c2").IntentId);
    }

    [Fact]
    public void AClaimThatDoesNotAnchor()
    {
        var p = FromText(Target, new AgentEdit("i1", "Seller", "Purchaser"), new AgentEdit("i2", "30", "45"));

        var unrealised = Assert.Single(p.UnrealisedClaims);
        Assert.Equal("e1", unrealised.Claim.Id);
        Assert.Equal(UnrealisedClaimReason.NotAnchored, unrealised.Reason);
        Assert.Equal(UnanchoredReason.NotFound, unrealised.AnchorFailure);
        Assert.Equal(["c1", "c3"], p.Unclaimed.Select(c => c.Id));
    }

    [Fact]
    public void AClaimOfAnUnknownIntentDoesNotAnchor()
    {
        var p = FromText(Target, new AgentEdit("i9", "Buyer", "Purchaser"));

        var unrealised = Assert.Single(p.UnrealisedClaims);
        Assert.Equal(UnrealisedClaimReason.NotAnchored, unrealised.Reason);
        Assert.Equal(UnanchoredReason.UnknownIntent, unrealised.AnchorFailure);
    }

    [Fact]
    public void AnAmbiguousClaimDoesNotAnchor()
    {
        var p = Proposal.FromText("a b a", "a c a", [I1], [new AgentEdit("i1", "a", "x")]);

        var unrealised = Assert.Single(p.UnrealisedClaims);
        Assert.Equal(UnanchoredReason.Ambiguous, unrealised.AnchorFailure);
        Assert.Equal([0, 4], unrealised.Candidates.Select(c => c.Start));
    }

    [Fact]
    public void AClaimWithContextAndAWiderReplace()
    {
        var p = FromText(Target, new AgentEdit("i2", "30 days", "45 days") { Before = "within " });

        Assert.Equal("i2", p.GetChange("c2").IntentId);
        Assert.Empty(p.UnrealisedClaims);
    }

    [Fact]
    public void AClaimRealisedByAnInsertionAtTheEdgeOfItsAnchor()
    {
        var p = FromText("The Buyer shall pay within 30 calendar days.", new AgentEdit("i2", "days", "calendar days"));

        var change = Assert.Single(p.Changes);
        Assert.Equal(("i2", 30, 0, "calendar "), (change.IntentId, change.Start, change.Length, change.NewText));
        Assert.Empty(p.UnrealisedClaims);
    }

    [Fact]
    public void AClaimForEveryOccurrence()
    {
        var p = Proposal.FromText("a b a", "x b x", [I1], [new AgentEdit("i1", "a", "x") { Occurrence = Occurrence.All }]);

        Assert.All(p.Changes, c => Assert.Equal("i1", c.IntentId));
        Assert.Equal(2, p.Changes.Length);
        Assert.Empty(p.Unclaimed);
    }

    [Fact]
    public void AClaimRealisedAtOnlySomeOfItsPlacesIsUnrealised()
    {
        var p = Proposal.FromText("a b a", "x b a", [I1], [new AgentEdit("i1", "a", "x") { Occurrence = Occurrence.All }]);

        Assert.Equal("i1", Assert.Single(p.Changes).IntentId);
        Assert.Equal(UnrealisedClaimReason.NotInTarget, Assert.Single(p.UnrealisedClaims).Reason);
    }

    [Fact]
    public void TheGranularityIsWordByDefault()
    {
        var word = Proposal.FromText("pay within abcde days", "pay within aXcYe days", [], []);
        var character = Proposal.FromText("pay within abcde days", "pay within aXcYe days", [], [], new HybridOptions { Granularity = DiffGranularity.Character });

        Assert.Equal(("abcde", "aXcYe"), (word.Base.Substring(Assert.Single(word.Changes).Start, word.Changes[0].Length), word.Changes[0].NewText));
        Assert.Equal(2, character.Changes.Length);
    }

    [Fact]
    public void AcceptingEveryChangeRendersTheTarget()
    {
        var rnd = new Random(5);
        for (var i = 0; i < 300; i++)
        {
            var baseText = RandomText(rnd, rnd.Next(30));
            var target = RandomText(rnd, rnd.Next(30));
            var granularity = (DiffGranularity)rnd.Next(3);
            var p = Proposal.FromText(baseText, target, [I1], [], new HybridOptions { Granularity = granularity });

            Assert.Equal(target, p.Preview());
            Assert.Equal(baseText, p.Apply());
            Assert.Equal(p.Changes.Length, p.Unclaimed.Length);
        }
    }

    [Fact]
    public void HybridProposalsKeepAnAttributedBase()
    {
        var round1 = ProposalTests.Example(new ProposalOptions { Id = "p" }).Accept("c1").Render(PendingPolicy.AsBase);

        var q = Proposal.FromText(round1, "The Purchaser shall pay within 60 days.", [I2], [new AgentEdit("i2", "30", "60")], null, new ProposalOptions { Id = "q" });
        var rendered = q.AcceptIntent("i2").Render(PendingPolicy.AsBase);

        Assert.Equal("The Purchaser shall pay within 60 days.", rendered.Text);
        Assert.Equal(new ChangeOrigin("p", "c1", "i1", ChangeState.Accepted, null), rendered.Spans.Single(s => s.Start == 4).Origin);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => Proposal.FromText((string)null!, "", [], []));
        Assert.Throws<ArgumentNullException>(() => Proposal.FromText("", null!, [], []));
        Assert.Throws<ArgumentNullException>(() => Proposal.FromText("", "", null!, []));
        Assert.Throws<ArgumentNullException>(() => Proposal.FromText("", "", [], null!));
        Assert.Throws<ArgumentException>(() => Proposal.FromText("", "", [], [null!]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HybridOptions { Granularity = (DiffGranularity)7 });
        Assert.Throws<ArgumentNullException>(() => new HybridOptions { Anchoring = null! });
    }

    private static string RandomText(Random rnd, int length)
    {
        var sb = new StringBuilder(length);
        for (var i = 0; i < length; i++)
            sb.Append("ab c\n."[rnd.Next(6)]);
        return sb.ToString();
    }
}
