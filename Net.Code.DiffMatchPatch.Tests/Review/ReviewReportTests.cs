#nullable enable

using System;
using System.Linq;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ReviewReportTests
{
    // "Buyer" at 4 and 40, "30" at 27, "within 30 days" at 20, "terminate" at 50.
    private const string Base = AnchoringTests.Base;

    private static string Items(ReviewReport report)
        => string.Join(" ", report.Items.Select(i => $"{i.Kind}:{string.Join(",", i.ChangeIds)}{(i.EditId is null ? "" : "/" + i.EditId)}{(i.IntentId is null ? "" : "@" + i.IntentId)}"));

    [Fact]
    public void AttentionFirst()
    {
        // c1: out of scope; c2: fuzzy; c3, c4: pending and exact; c5: unclaimed (a change without intent from a hybrid proposal).
        var intents = new[] { new Intent("i1", "a"), new Intent("i2", "b") };
        var p = Proposal.FromEdits(
            Base,
            intents,
            [
                new AgentEdit("i1", "The Buyer shall", "The Purchaser shall"),
                new AgentEdit("i2", "witin 30 days", "within 45 days"),
                new AgentEdit("i2", "terminate", "end"),
                new AgentEdit("i1", "may", "can"),
            ],
            new AnchorOptions { AllowFuzzy = true, AllowWhitespaceNormalization = false, MatchThreshold = 0.2 },
            new ProposalOptions { Id = "p" })
            .WithBrief(Brief.Empty with { Scope = [new TextRange(10, 50)] });

        var report = p.Review();

        Assert.Equal("OutOfScope:c1 Fuzzy:c2/e2@i2 Pending:c3@i1 Pending:c4@i2", Items(report));
        Assert.True(report.RequiresAttention);
        Assert.Equal(1, report.Counts[ReviewItemKind.OutOfScope]);
        Assert.Equal(2, report.Counts[ReviewItemKind.Pending]);
        Assert.False(report.Counts.ContainsKey(ReviewItemKind.Stale));
    }

    [Fact]
    public void UnclaimedChangesComeAfterViolations()
    {
        var p = Proposal.FromText(
            ProposalTests.Base,
            "The Purchaser shall pay within 45 days!",
            [ProposalTests.I1, ProposalTests.I2],
            [new AgentEdit("i1", "Buyer", "Purchaser"), new AgentEdit("i2", "30", "60")],
            null,
            new ProposalOptions { Id = "p" })
            .WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5)] });

        Assert.Equal("Protected:c1 Unclaimed:c2 Unclaimed:c3 UnrealisedClaim:/e2@i2", Items(p.Review()));
    }

    [Fact]
    public void NothingToFlag()
    {
        var p = ProposalTests.Example(new ProposalOptions { Id = "p" });

        var report = p.Review();

        Assert.False(report.RequiresAttention);
        Assert.Equal("Pending:c1@i1 Pending:c2@i2", Items(report));
        Assert.Empty(report.Violations);
    }

    [Fact]
    public void PendingChangesAreGroupedByIntentInIntentOrder()
    {
        var p = Proposal.FromChanges(
            ProposalTests.Base,
            [new Intent("i2", "b") { Cohesion = Cohesion.Divisible }, new Intent("i1", "a") { Cohesion = Cohesion.Divisible }],
            [
                new ProposedChange("a", "i1", 0, 3, "A"),
                new ProposedChange("b", "i2", 4, 5, "B"),
                new ProposedChange("c", "i1", 10, 5, "C"),
                new ProposedChange("d", null, 16, 3, "D"),
                new ProposedChange("e", "i2", 27, 2, "E"),
            ]);

        Assert.Equal("Pending:b@i2 Pending:e@i2 Pending:c@i1 Pending:d", Items(p.Accept("a").Review()));
    }

    [Fact]
    public void UnanchoredEditsAndWhitespaceNormalizedChanges()
    {
        var p = Proposal.FromEdits(
            Base,
            [AnchoringTests.I1, AnchoringTests.I2],
            [
                new AgentEdit("i1", "Buyer", "Purchaser"),
                new AgentEdit("i2", "within  30", "within 45"),
            ],
            null,
            new ProposalOptions { Id = "p" });

        Assert.Equal("UnanchoredEdit:/e1@i1 WhitespaceNormalized:c1/e2@i2", Items(p.Review()));
    }

    [Fact]
    public void FuzzyBeforeWhitespaceNormalizedAndInBaseOrderWithinEach()
    {
        var p = Proposal.FromEdits(
            "alpha beta  gamma delta epsilon zeta  eta theta",
            [new Intent("i1", "a") { Cohesion = Cohesion.Divisible }],
            [
                new AgentEdit("i1", "zeta eta", "Z E"),
                new AgentEdit("i1", "epsilom", "EPS"),
                new AgentEdit("i1", "beta gamma", "B G"),
                new AgentEdit("i1", "alpga", "ALPHA"),
            ],
            new AnchorOptions { AllowFuzzy = true, MatchThreshold = 0.25 },
            new ProposalOptions { Id = "p" });

        Assert.Equal(
            "Fuzzy:c1/e4@i1 Fuzzy:c3/e2@i1 WhitespaceNormalized:c2/e3@i1 WhitespaceNormalized:c4/e1@i1",
            Items(p.Review()));
    }

    [Fact]
    public void OutsideIntentRegion()
    {
        var i2 = AnchoringTests.I2 with { Within = [new RegionAnchor("within 30 days")] };
        var p = Proposal.FromEdits(
            Base,
            [AnchoringTests.I1, i2 with { Cohesion = Cohesion.Divisible }],
            [new AgentEdit("i2", "30", "45"), new AgentEdit("i2", "Buyer may", "Purchaser may")],
            null,
            new ProposalOptions { Id = "p" });

        var report = p.Review();

        Assert.Equal("OutsideIntentRegion:c2@i2 Pending:c1@i2", Items(report));
        Assert.True(report.RequiresAttention);
    }

    [Fact]
    public void AChangeInsideItsRegionIsNotReported()
    {
        var i2 = AnchoringTests.I2 with { Within = [new RegionAnchor("within 30 days")] };
        var p = Proposal.FromEdits(Base, [AnchoringTests.I1, i2], [new AgentEdit("i2", "30", "45")], null, new ProposalOptions { Id = "p" });

        Assert.Equal("Pending:c1@i2", Items(p.Review()));
    }

    [Fact]
    public void AnInsertionAtARegionBoundaryIsInside()
    {
        var i2 = AnchoringTests.I2 with { Within = [new RegionAnchor("30")], Cohesion = Cohesion.Divisible };
        var p = Proposal.FromEdits(
            Base,
            [AnchoringTests.I1, i2],
            [new AgentEdit("i2", "30", "about 30") { Before = "within " }, new AgentEdit("i2", "30", "30.0") { After = " days" }],
            null,
            new ProposalOptions { Id = "p" });

        Assert.Equal([(27, 0, "about "), (29, 0, ".0")], p.Changes.Select(c => (c.Start, c.Length, c.NewText)));
        Assert.DoesNotContain(p.Review().Items, i => i.Kind == ReviewItemKind.OutsideIntentRegion);
    }

    [Fact]
    public void ARegionThatDoesNotAnchor()
    {
        var i2 = AnchoringTests.I2 with { Within = [new RegionAnchor("Section 4")] };
        var p = Proposal.FromEdits(Base, [AnchoringTests.I1, i2], [new AgentEdit("i2", "30", "45"), new AgentEdit("i2", "may", "can")], null, new ProposalOptions { Id = "p" });

        var report = p.Review();

        Assert.Equal("UnanchoredRegion:@i2 Pending:c1@i2 Pending:c2@i2", Items(report));
        Assert.Contains("Section 4", report.Items[0].Message);
    }

    [Fact]
    public void ItemsCarryMessages()
    {
        var p = ProposalTests.Example(new ProposalOptions { Id = "p" }).WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5)] });

        Assert.All(p.Review().Items, i => Assert.False(string.IsNullOrWhiteSpace(i.Message)));
        Assert.NotNull(p.Review().Items[0].Violation);
    }
}
