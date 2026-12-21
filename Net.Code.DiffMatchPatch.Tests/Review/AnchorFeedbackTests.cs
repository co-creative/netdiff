#nullable enable

using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;
using static Net.Code.DiffMatchPatch.Tests.Review.AnchoringTests;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class AnchorFeedbackTests
{
    [Test]
    public async Task FeedbackForAnAmbiguousEdit()
    {
        var feedback = Anchor(new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        await Assert.That(feedback).Contains("e1");
        await Assert.That(feedback).Contains("ambiguous");
        await Assert.That(feedback).Contains("2 matches");
        await Assert.That(feedback).Contains("line 1, column 5");
        await Assert.That(feedback).Contains("line 1, column 41");
        await Assert.That(feedback).Contains("\"before\"");
        await Assert.That(feedback).Contains("\"after\"");
        await Assert.That(feedback).Contains("\"occurrence\"");
    }

    [Test]
    public async Task FeedbackForANotFoundEdit()
    {
        var feedback = Anchor(new AgentEdit("i2", "within 31 days", "within 45 days")).AnchorReport.ToFeedback();

        await Assert.That(feedback).Contains("e1");
        await Assert.That(feedback).Contains("not found");
        await Assert.That(feedback).Contains("line 1, column 21: \"within 30 days. The Buyer may terminate.\"");
        await Assert.That(feedback).Contains("copied exactly");
    }

    [Test]
    public async Task Json()
    {
        var p = Anchor(
            new AgentEdit("i1", "Buyer", "Purchaser"),
            new AgentEdit("i2", "pay within 30", "pay within 45"),
            new AgentEdit("i2", "30 days", "60 days"));

        using var feedback = System.Text.Json.JsonDocument.Parse(p.AnchorReport.ToFeedbackJson());

        var edits = feedback.RootElement.GetProperty("unanchoredEdits").EnumerateArray().ToList();
        await Assert.That(edits.Count).IsEqualTo(2);
        var ambiguous = edits[0];
        await Assert.That(ambiguous.GetProperty("id").GetString()).IsEqualTo("e1");
        await Assert.That(ambiguous.GetProperty("intentId").GetString()).IsEqualTo("i1");
        await Assert.That(ambiguous.GetProperty("reason").GetString()).IsEqualTo("ambiguous");
        var candidates = ambiguous.GetProperty("candidates").EnumerateArray().ToList();
        await Assert.That(candidates.Select(c => (c.GetProperty("line").GetInt32(), c.GetProperty("column").GetInt32(), c.GetProperty("start").GetInt32(), c.GetProperty("length").GetInt32()))).IsEquivalentTo([(1, 5, 4, 5), (1, 41, 40, 5)], CollectionOrdering.Matching);
        await Assert.That(candidates[0].GetProperty("quote").GetString()).StartsWith("Buyer shall pay");
        await Assert.That(candidates[0].GetProperty("score").GetDouble()).IsEqualTo(0);
        await Assert.That(ambiguous.GetProperty("fix").GetString()).Contains("\"occurrence\"");
        await Assert.That(ambiguous.TryGetProperty("overlapsChangeId", out _)).IsFalse();
        await Assert.That(edits[1].GetProperty("reason").GetString()).IsEqualTo("overlaps");
        await Assert.That(edits[1].GetProperty("overlapsChangeId").GetString()).IsEqualTo("c1");
    }

    [Test]
    public async Task EmptyJsonFeedbackWhenEveryEditIsExact()
        => await Assert.That(Anchor(new AgentEdit("i2", "30 days", "45 days")).AnchorReport.ToFeedbackJson()).IsEqualTo("""{"unanchoredEdits":[]}""");

    [Test]
    public async Task FeedbackForEveryReason()
    {
        var p = Anchor(
            new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.Nth(3) },
            new AgentEdit("i2", "pay within 30", "pay within 45"),
            new AgentEdit("i2", "30 days", "60 days"),
            new AgentEdit("i9", "terminate", "end"));

        var feedback = p.AnchorReport.ToFeedback();

        await Assert.That(feedback).Contains("e1: occurrence 3 is out of range: 2 matches");
        await Assert.That(feedback).Contains("e3: overlaps change c1");
        await Assert.That(feedback).Contains("e4: names the unknown intent \"i9\"");
        await Assert.That(feedback).Contains("\"i1\", \"i2\"");
    }

    [Test]
    public async Task EmptyFeedbackWhenEveryEditIsExact()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"), new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All });

        await Assert.That(p.AnchorReport.ToFeedback()).IsEqualTo("");
        await Assert.That(p.AnchorReport.UnanchoredEdits).IsEmpty();
        await Assert.That(p.AnchorReport.InexactChanges).IsEmpty();
    }

    [Test]
    public async Task TheReportListsUnanchoredEditsAndInexactChanges()
    {
        var p = Anchor(
            "The Buyer shall pay\nwithin 30 days.",
            null,
            new AgentEdit("i2", "pay within 30", "pay within 45"),
            new AgentEdit("i1", "Seller", "Purchaser"),
            new AgentEdit("i1", "Buyer", "Purchaser"));

        await Assert.That(p.AnchorReport.InexactChanges.Select(c => c.Origin!.EditId!)).IsEquivalentTo(["e1"], CollectionOrdering.Matching);
        await Assert.That(p.AnchorReport.UnanchoredEdits.Select(u => u.Edit.Id!)).IsEquivalentTo(["e2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task QuotesAreCutAt40Characters()
    {
        var baseText = "intro " + new string('a', 30) + " Buyer " + new string('b', 60) + " Buyer end";
        var feedback = Anchor(baseText, null, new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        await Assert.That(feedback).Contains("\"Buyer " + new string('b', 34) + "...\"");
        await Assert.That(feedback).Contains("\"Buyer end\"");
    }

    [Test]
    public async Task QuotesShowLineBreaksEscaped()
    {
        var feedback = Anchor("a Buyer\r\nb Buyer\tc", null, new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        await Assert.That(feedback).Contains("\"Buyer\\r\\nb Buyer\\tc\"");
    }

    [Test]
    public async Task LineAndColumnWithCrlf()
    {
        var feedback = Anchor("first\r\nsecond Buyer\r\nthe Buyer", null, new AgentEdit("i1", "Buyer", "Purchaser")).AnchorReport.ToFeedback();

        await Assert.That(feedback).Contains("line 2, column 8");
        await Assert.That(feedback).Contains("line 3, column 5");
    }
}
