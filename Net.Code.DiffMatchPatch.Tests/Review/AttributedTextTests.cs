#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;
using static Net.Code.DiffMatchPatch.Tests.Review.ProposalTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class AttributedTextTests
{
    private const string ProposalId = "p";

    private static Proposal P() => Example(new ProposalOptions { Id = ProposalId });

    private static AttributedSpan Span(int start, int length, SpanOrigin origin) => new(start, length, origin);

    private static ChangeOrigin Origin(string changeId, string? intentId, ChangeState state, DecisionMetadata? decision = null, string proposalId = ProposalId)
        => new(proposalId, changeId, intentId, state, decision);

    [Test]
    public async Task AcceptedChange()
    {
        var rendered = P().Accept("c1").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Text).IsEqualTo("The Purchaser shall pay within 30 days.");
        await Assert.That(rendered.Spans.ToArray()).IsEquivalentTo([Span(0, 4, new BaseOrigin(0)), Span(4, 9, Origin("c1", "i1", ChangeState.Accepted)), Span(13, 26, new BaseOrigin(9))], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Preview()
    {
        var rendered = P().Accept("c1").Render(PendingPolicy.AsProposed);

        await Assert.That(rendered.Spans.ToArray()).IsEquivalentTo([
                Span(0, 4, new BaseOrigin(0)),
                Span(4, 9, Origin("c1", "i1", ChangeState.Accepted)),
                Span(13, 18, new BaseOrigin(9)),
                Span(31, 2, Origin("c2", "i2", ChangeState.Pending)),
                Span(33, 6, new BaseOrigin(29)),
            ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task NothingDecidedIsOneBaseSpan()
        => await Assert.That(P().Render(PendingPolicy.AsBase).Spans.ToArray()).IsEquivalentTo([Span(0, Base.Length, new BaseOrigin(0))], CollectionOrdering.Matching);

    [Test]
    public async Task TheEmptyTextHasNoSpans()
        => await Assert.That(Proposal.FromChanges("", [], []).Render(PendingPolicy.AsProposed).Spans).IsEmpty();

    [Test]
    public async Task ADeletionHasNoSpan()
    {
        var rendered = Proposal.FromChanges("abcdef", [], [new ProposedChange("d", null, 2, 2, "")], new ProposalOptions { Id = ProposalId })
            .Accept("d").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Text).IsEqualTo("abef");
        await Assert.That(rendered.Spans.ToArray()).IsEquivalentTo([Span(0, 2, new BaseOrigin(0)), Span(2, 2, new BaseOrigin(4))], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AnEmptyInsertionLeavesTheBaseInOneSpan()
    {
        var rendered = Proposal.FromChanges("abcdef", [], [new ProposedChange("n", null, 2, 0, "")])
            .Accept("n").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Spans.ToArray()).IsEquivalentTo([Span(0, 6, new BaseOrigin(0))], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AModifiedChangeIsAttributedToTheChange()
    {
        var rendered = P().Modify("c2", "60").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Spans[1]).IsEqualTo(Span(27, 2, Origin("c2", "i2", ChangeState.Modified)));
    }

    [Test]
    public async Task DecisionMetadataOnOrigins()
    {
        var who = new DecisionMetadata(Actor: "reviewer-1", Comment: "Defined term");

        var rendered = P().Accept("c1", who).Render(PendingPolicy.AsBase);

        var span = rendered.Spans[1];
        await Assert.That((span.Start, span.Length)).IsEqualTo((4, 9));
        await Assert.That((await Assert.That(span.Origin).IsTypeOf<ChangeOrigin>())!.Decision).IsEqualTo(who);
    }

    [Test]
    public async Task OriginsListTheDistinctNonBaseOriginsInTextOrder()
    {
        var rendered = P().Accept("c2").Accept("c1").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Origins.ToArray()).IsEquivalentTo(new SpanOrigin[] { Origin("c1", "i1", ChangeState.Accepted), Origin("c2", "i2", ChangeState.Accepted) }, CollectionOrdering.Matching);
        await Assert.That(P().Render(PendingPolicy.AsBase).Origins).IsEmpty();
    }

    [Test]
    public async Task AttributedTextsWithEqualSpansAreEqual()
    {
        var a = P().Accept("c1").Render(PendingPolicy.AsBase);
        var b = P().Accept("c1").Render(PendingPolicy.AsBase);
        var c = P().Accept("c1", new DecisionMetadata("someone")).Render(PendingPolicy.AsBase);

        await Assert.That(b).IsEqualTo(a);
        await Assert.That(b.GetHashCode()).IsEqualTo(a.GetHashCode());
        await Assert.That(c).IsNotEqualTo(a);
    }

    [Test]
    public async Task OriginsValidateTheirArguments()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BaseOrigin(-1));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ChangeOrigin(null!, "c1", null, ChangeState.Accepted, null));
        Assert.ThrowsExactly<ArgumentException>(() => new ChangeOrigin("p", "", null, ChangeState.Accepted, null));
        Assert.ThrowsExactly<ArgumentException>(() => new ChangeOrigin("p", "c1", "", ChangeState.Accepted, null));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AttributedSpan(-1, 1, new BaseOrigin(0)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AttributedSpan(0, 0, new BaseOrigin(0)));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AttributedSpan(0, 1, null!));
        await Assert.That(new ExternalOrigin()).IsEqualTo(new ExternalOrigin());
    }

    [Test]
    public async Task RoundTwoKeepsRoundOneOrigins()
    {
        var a = P().Accept("c1").Render(PendingPolicy.AsBase);
        var q = Proposal.FromChanges(a, [], [new ProposedChange("k1", null, 31, 2, "60")], new ProposalOptions { Id = "q" });

        var rendered = q.Accept("k1").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Text).IsEqualTo("The Purchaser shall pay within 60 days.");
        await Assert.That(q.Base).IsEqualTo(a.Text);
        await Assert.That(rendered.Spans.ToArray()).IsEquivalentTo([
                Span(0, 4, new BaseOrigin(0)),
                Span(4, 9, Origin("c1", "i1", ChangeState.Accepted)),
                Span(13, 18, new BaseOrigin(9)),
                Span(31, 2, Origin("k1", null, ChangeState.Accepted, proposalId: "q")),
                Span(33, 6, new BaseOrigin(29)),
            ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task RoundTwoSplitsAndCombinesRoundOneSpans()
    {
        // Round two replaces the middle of round one's change and the base text right after it.
        var a = P().Accept("c1").Render(PendingPolicy.AsBase);
        var q = Proposal.FromChanges(a, [], [new ProposedChange("k1", null, 8, 7, "-")], new ProposalOptions { Id = "q" });

        var rendered = q.Accept("k1").Render(PendingPolicy.AsBase);

        await Assert.That(rendered.Text).IsEqualTo("The Purc-hall pay within 30 days.");
        await Assert.That(rendered.Spans.ToArray()).IsEquivalentTo([
                Span(0, 4, new BaseOrigin(0)),
                Span(4, 4, Origin("c1", "i1", ChangeState.Accepted)),
                Span(8, 1, Origin("k1", null, ChangeState.Accepted, proposalId: "q")),
                Span(9, 24, new BaseOrigin(11)),
            ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AStringBaseRendersLikeItsPlainAttribution()
    {
        var plain = P().Render(PendingPolicy.AsBase);
        var fromString = Proposal.FromChanges(Base, [I1, I2], [C1, C2], new ProposalOptions { Id = ProposalId });
        var fromAttributed = Proposal.FromChanges(plain, [I1, I2], [C1, C2], new ProposalOptions { Id = ProposalId });

        await Assert.That(fromAttributed.Accept("c2").Render(PendingPolicy.AsProposed)).IsEqualTo(fromString.Accept("c2").Render(PendingPolicy.AsProposed));
        await Assert.That(fromAttributed).IsEqualTo(fromString);
    }

    [Test]
    public async Task AnAttributedBaseIsPartOfTheProposalsEquality()
    {
        var a = P().Accept("c1").Render(PendingPolicy.AsBase);
        var options = new ProposalOptions { Id = "q" };

        await Assert.That(Proposal.FromChanges(a, [], [], options)).IsNotEqualTo(Proposal.FromChanges(a.Text, [], [], options));
    }

    [Test]
    public void AnAttributedBaseIsRequired()
        => Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromChanges((AttributedText)null!, [], []));

    [Test]
    public async Task SpansCoverTheText()
    {
        var rnd = new Random(7);
        for (var i = 0; i < 500; i++)
        {
            var proposal = RandomProposal(rnd, RandomText(rnd, rnd.Next(25)), "p");
            foreach (var policy in new[] { PendingPolicy.AsBase, PendingPolicy.AsProposed })
            {
                var round1 = proposal.Render(policy);
                await AssertCovers(round1, proposal, null);

                var next = RandomProposal(rnd, round1, "q");
                await AssertCovers(next.Render(policy), next, round1);
            }
        }
    }

    private static async Task AssertCovers(AttributedText rendered, Proposal proposal, AttributedText? attributedBase)
    {
        var position = 0;
        AttributedSpan? previous = null;
        foreach (var span in rendered.Spans)
        {
            await Assert.That(span.Start).IsEqualTo(position);
            await Assert.That(span.Length > 0).IsTrue();
            var text = rendered.Text.Substring(span.Start, span.Length);
            if (span.Origin is BaseOrigin baseOrigin && attributedBase is null)
                await Assert.That(text).IsEqualTo(proposal.Base.Substring(baseOrigin.BaseStart, span.Length));
            if (previous is { } p)
            {
                var combinable = p.Origin is BaseOrigin b1
                    ? span.Origin is BaseOrigin b2 && b2.BaseStart == b1.BaseStart + p.Length
                    : p.Origin.Equals(span.Origin);
                await Assert.That(combinable).IsFalse().Because($"The spans at {p.Start} and {span.Start} should have been combined.");
            }
            position += span.Length;
            previous = span;
        }
        await Assert.That(position).IsEqualTo(rendered.Text.Length);

        // Every change origin names a change of this proposal or one of the base's origins.
        foreach (var origin in rendered.Origins.OfType<ChangeOrigin>())
        {
            if (origin.ProposalId == proposal.Id)
                await Assert.That(proposal.Changes).Contains(c => c.Id == origin.ChangeId && c.State == origin.State);
            else
                await Assert.That(attributedBase!.Origins).Contains(origin);
        }
    }

    private static string RandomText(Random rnd, int length)
        => new(Enumerable.Range(0, length).Select(_ => "ab \n"[rnd.Next(4)]).ToArray());

    private static Proposal RandomProposal(Random rnd, string baseText, string id)
        => RandomProposal(rnd, baseText.Length, changes => Proposal.FromChanges(baseText, [], changes, new ProposalOptions { Id = id }));

    private static Proposal RandomProposal(Random rnd, AttributedText baseText, string id)
        => RandomProposal(rnd, baseText.Text.Length, changes => Proposal.FromChanges(baseText, [], changes, new ProposalOptions { Id = id }));

    private static Proposal RandomProposal(Random rnd, int baseLength, Func<List<ProposedChange>, Proposal> create)
    {
        var changes = new List<ProposedChange>();
        var position = 0;
        while (position <= baseLength && rnd.Next(3) > 0)
        {
            var start = position + rnd.Next(baseLength - position + 1);
            var length = rnd.Next(Math.Min(4, baseLength - start) + 1);
            changes.Add(new ProposedChange($"c{changes.Count + 1}", null, start, length, RandomText(rnd, rnd.Next(4))));
            position = start + length + 1;
        }

        var proposal = create(changes);
        foreach (var change in changes)
        {
            proposal = rnd.Next(4) switch
            {
                0 => proposal.Accept(change.Id),
                1 => proposal.Reject(change.Id),
                2 => proposal.Modify(change.Id, RandomText(rnd, rnd.Next(3))),
                _ => proposal,
            };
        }
        return proposal;
    }
}
