#nullable enable

using System.Linq;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

using static Net.Code.DiffMatchPatch.Tests.Review.AnchoringTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class AnchorFeedbackTests
{
    [Fact]
    public void FeedbackForAnAmbiguousEdit()
    {
        var feedback = Anchor(new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        Assert.Contains("e1", feedback);
        Assert.Contains("ambiguous", feedback);
        Assert.Contains("2 matches", feedback);
        Assert.Contains("line 1, column 5", feedback);
        Assert.Contains("line 1, column 41", feedback);
        Assert.Contains("\"before\"", feedback);
        Assert.Contains("\"after\"", feedback);
        Assert.Contains("\"occurrence\"", feedback);
    }

    [Fact]
    public void FeedbackForANotFoundEdit()
    {
        var feedback = Anchor(new AgentEdit("i2", "within 31 days", "within 45 days")).AnchorReport.ToFeedback();

        Assert.Contains("e1", feedback);
        Assert.Contains("not found", feedback);
        Assert.Contains("line 1, column 21: \"within 30 days. The Buyer may terminate.\"", feedback);
        Assert.Contains("copied exactly", feedback);
    }

    [Fact]
    public void FeedbackForEveryReason()
    {
        var p = Anchor(
            new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.Nth(3) },
            new AgentEdit("i2", "pay within 30", "pay within 45"),
            new AgentEdit("i2", "30 days", "60 days"),
            new AgentEdit("i9", "terminate", "end"));

        var feedback = p.AnchorReport.ToFeedback();

        Assert.Contains("e1: occurrence 3 is out of range: 2 matches", feedback);
        Assert.Contains("e3: overlaps change c1", feedback);
        Assert.Contains("e4: names the unknown intent \"i9\"", feedback);
        Assert.Contains("\"i1\", \"i2\"", feedback);
    }

    [Fact]
    public void EmptyFeedbackWhenEveryEditIsExact()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"), new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All });

        Assert.Equal("", p.AnchorReport.ToFeedback());
        Assert.Empty(p.AnchorReport.UnanchoredEdits);
        Assert.Empty(p.AnchorReport.InexactChanges);
    }

    [Fact]
    public void TheReportListsUnanchoredEditsAndInexactChanges()
    {
        var p = Anchor(
            "The Buyer shall pay\nwithin 30 days.",
            null,
            new AgentEdit("i2", "pay within 30", "pay within 45"),
            new AgentEdit("i1", "Seller", "Purchaser"),
            new AgentEdit("i1", "Buyer", "Purchaser"));

        Assert.Equal(["e1"], p.AnchorReport.InexactChanges.Select(c => c.Origin!.EditId));
        Assert.Equal(["e2"], p.AnchorReport.UnanchoredEdits.Select(u => u.Edit.Id));
    }

    [Fact]
    public void QuotesAreCutAt40Characters()
    {
        var baseText = "intro " + new string('a', 30) + " Buyer " + new string('b', 60) + " Buyer end";
        var feedback = Anchor(baseText, null, new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        Assert.Contains("\"Buyer " + new string('b', 34) + "...\"", feedback);
        Assert.Contains("\"Buyer end\"", feedback);
    }

    [Fact]
    public void QuotesShowLineBreaksEscaped()
    {
        var feedback = Anchor("a Buyer\r\nb Buyer\tc", null, new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        Assert.Contains("\"Buyer\\r\\nb Buyer\\tc\"", feedback);
    }

    [Fact]
    public void LineAndColumnWithCrlf()
    {
        var feedback = Anchor("first\r\nsecond Buyer\r\nthe Buyer", null, new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        Assert.Contains("line 2, column 8", feedback);
        Assert.Contains("line 3, column 5", feedback);
    }
}
