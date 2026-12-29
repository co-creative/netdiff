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

    private const string Anywhere = "in any country in which it or its subcontractors operate";
    private const string Europe = "only in the European Economic Area";

    private static string[] Edits(Proposal p) => [.. p.Changes.Select(c => $"{c.IntentId ?? "-"}: {p.Base.Substring(c.Start, c.Length)} -> {c.NewText}")];

    [Test]
    public async Task ARewrittenPhraseIsOneChange()
    {
        var (from, to) = ($"The data may be stored {Anywhere}. It is due in 30 days.", $"The data may be stored {Europe}. It is due in 45 days.");

        var p = Proposal.FromText(from, to, [], []);
        await Assert.That(Edits(p)).IsEquivalentTo([$"-: {Anywhere} -> {Europe}", "-: 30 -> 45"], CollectionOrdering.Matching);
        await Assert.That(p.Unclaimed.Select(c => c.Id)).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);

        await Assert.That(Proposal.FromText(from, to, [], [], new HybridOptions { JoinChanges = false }).Changes.Length).IsEqualTo(6);
    }

    [Test]
    [Arguments("\n")]
    [Arguments("\r\n")]
    [Arguments("\r")]
    public async Task ChangesOnTwoLinesAreNeverJoined(string lineBreak)
    {
        string[] from = ["5.3 The Supplier may charge interest on late amounts.", "", "5.4 Fees rise once a year after notice."];
        string[] to = ["5.3 No penalty applies when payment arrives late.", "", "5.4 Prices follow the consumer index only."];

        var p = Proposal.FromText(string.Join(lineBreak, from), string.Join(lineBreak, to), [], []);

        await Assert.That(Edits(p)).IsEquivalentTo(
            ["-: The Supplier may charge interest on late amounts -> No penalty applies when payment arrives late", "-: Fees rise once a year after notice -> Prices follow the consumer index only"],
            CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("within 30 days and 12 months of notice", "within 60 days and 24 months of notice", 2)]
    [Arguments("the big red house", "the small blue house", 1)]
    [Arguments("on 1 May 2026", "on 2 June 2026", 1)]
    [Arguments("a b", "a x b y", 1)]
    public async Task ChangesAreJoinedOnlyAcrossALittleText(string from, string to, int changes)
        => await Assert.That(Proposal.FromText(from, to, [], []).Changes.Length).IsEqualTo(changes);

    [Test]
    public async Task AClaimForAPartKeepsItsPartAndTheRestIsUnexplained()
    {
        var p = Proposal.FromText($"stored {Anywhere}.", $"stored {Europe}.", [I1], [new AgentEdit("i1", "in any country", "only")]);

        await Assert.That(Edits(p)).IsEquivalentTo(
            ["i1: in any country -> only", "-: which it or its subcontractors operate -> the European Economic Area"], CollectionOrdering.Matching);
        await Assert.That(p.Unclaimed.Select(c => c.Id)).IsEquivalentTo(["c2"]);
        await Assert.That(p.UnrealisedClaims).IsEmpty();
    }

    [Test]
    public async Task ChangesOfTwoIntentsAreNotJoined()
    {
        var p = Proposal.FromText("Ann 30", "Bob 90", [I1, I2], [new AgentEdit("i1", "Ann", "Bob"), new AgentEdit("i2", "30", "90")]);

        await Assert.That(Edits(p)).IsEquivalentTo(["i1: Ann -> Bob", "i2: 30 -> 90"], CollectionOrdering.Matching);
        await Assert.That(Edits(Proposal.FromText("Ann 30", "Bob 90", [I1], [new AgentEdit("i1", "Ann 30", "Bob 90")]))).IsEquivalentTo(["i1: Ann 30 -> Bob 90"]);
    }

    [Test]
    public async Task JoiningChangesNeitherTheResultNorTheClaims()
    {
        var rnd = new Random(11);
        string[] words = ["a", "b", "c", "d", " ", " ", " ", "\n", ",", "\u4e2d"];
        for (var i = 0; i < 500; i++)
        {
            string Text() => string.Concat(Enumerable.Range(0, rnd.Next(25)).Select(_ => words[rnd.Next(words.Length)]));
            var (from, to) = (Text(), Text());
            AgentEdit[] claims = [new("i1", "a", "b") { Occurrence = Occurrence.All }, new("i2", "c d", "d")];

            var joined = Proposal.FromText(from, to, [I1, I2], claims);
            var smallest = Proposal.FromText(from, to, [I1, I2], claims, new HybridOptions { JoinChanges = false });

            await Assert.That(joined.Preview()).IsEqualTo(to);
            await Assert.That(joined.UnrealisedClaims.SequenceEqual(smallest.UnrealisedClaims)).IsTrue();
            // Every smallest change lies in one joined change, with the same intent.
            await Assert.That(smallest.Changes.All(s => joined.Changes.Count(j => j.Start <= s.Start && s.End <= j.End && j.IntentId == s.IntentId) >= 1)).IsTrue();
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
