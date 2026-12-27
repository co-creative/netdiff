#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class ProposalJsonTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    /// <summary>A proposal with every part: decisions with metadata, a choice group, unanchored edits and regions, a brief.</summary>
    private static Proposal Rich()
    {
        const string text = "The Seller shall deliver the Goods. The Seller shall invoice the Buyer. Payment within 30 days.";
        var intents = new[]
        {
            new Intent("i1", "Rename the Seller") { Rationale = "Defined term", Cohesion = Cohesion.Divisible, Producer = "agent-a" },
            new Intent("i2", "Longer payment term") { Requires = ["i1"], Within = [new RegionAnchor("Payment within") { After = " 30" }] },
            new Intent("i3", "Alternative term"),
        };
        var edits = new[]
        {
            new AgentEdit("i1", "Seller", "Supplier") { Occurrence = Occurrence.All },
            new AgentEdit("i2", "30 days", "forty-five (45) days") { Before = "within ", ChoiceKey = "term" },
            new AgentEdit("i3", "30 days", "sixty (60) days") { ChoiceKey = "term" },
            new AgentEdit("i1", "Vendor", "Supplier"),
            new AgentEdit("i2", "Buyer", "Customer") { Occurrence = Occurrence.Nth(3) },
        };
        var p = Proposal.FromEdits(text, intents, edits, new AnchorOptions { AllowFuzzy = true, MatchThreshold = 0.3 }, new ProposalOptions { Id = "rich" });
        var first = p.Changes.First(c => c.IntentId == "i1").Id;
        return p
            .Accept(first, new DecisionMetadata("ann", At, "ok") { Properties = ImmutableDictionaryOf(("ticket", "42")) })
            .Choose(p.Changes.First(c => c.ChoiceKey == "term").Id)
            .Modify(p.Changes.First(c => c.ChoiceKey == "term").Id, "forty (40) days", new DecisionMetadata("bob", null, null))
            .WithBrief(Brief.Empty with
            {
                Scope = [new TextRange(0, text.Length)],
                Protect = [new TextRange(4, 6)],
                Preserve = [new PreservePattern("numbers", @"\(\d+\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)],
            });
    }

    private static System.Collections.Immutable.ImmutableDictionary<string, string> ImmutableDictionaryOf(params (string Key, string Value)[] pairs)
        => System.Collections.Immutable.ImmutableDictionary.CreateRange(pairs.Select(p => new KeyValuePair<string, string>(p.Key, p.Value)));

    [Test]
    public async Task RoundTrip()
    {
        var p = Rich();
        await Assert.That(p.UnanchoredEdits).IsNotEmpty();
        await Assert.That(p.ChoiceGroups).IsNotEmpty();

        var json = ProposalJson.Serialize(p);
        var q = ProposalJson.Deserialize(json);

        await Assert.That(q).IsEqualTo(p);
        await Assert.That(q.Changes.AsEnumerable()).IsEquivalentTo(p.Changes.AsEnumerable(), CollectionOrdering.Matching);
        await Assert.That(q.UnanchoredEdits.AsEnumerable()).IsEquivalentTo(p.UnanchoredEdits.AsEnumerable(), CollectionOrdering.Matching);
        await Assert.That(q.Brief.Preserve.AsEnumerable()).IsEquivalentTo(p.Brief.Preserve.AsEnumerable(), CollectionOrdering.Matching);
        await Assert.That(q.Render(PendingPolicy.AsProposed)).IsEqualTo(p.Render(PendingPolicy.AsProposed));
        await Assert.That(ProposalJson.Serialize(q)).IsEqualTo(json);
    }

    [Test]
    [Arguments(null, 3)]
    [Arguments("character", 3)]
    [Arguments("word", 5)]
    public async Task TheGranularityOfTheAnchoringIsStored(string? stored, int length)
    {
        var p = Proposal.FromEdits("The Buyer pays.", [new Intent("i1", "Rename")], [new AgentEdit("i1", "Vendor", "Customer")]);
        var root = JsonNode.Parse(ProposalJson.Serialize(p))!;
        await Assert.That((string?)root["anchorOptions"]!["granularity"]).IsEqualTo("word");

        // A document of 2.0 has none, and its changes are in characters.
        if (stored is null) root["anchorOptions"]!.AsObject().Remove("granularity");
        else root["anchorOptions"]!["granularity"] = stored;
        var corrected = ProposalJson.Deserialize(root.ToJsonString()).Reanchor([new AgentEdit("i1", "Buyer", "Customer") { Id = "e1" }]);

        await Assert.That(corrected.Changes[0].Length).IsEqualTo(length);
    }

    [Test]
    public async Task TheFormatIsCamelCaseWithStringEnums()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(Rich()))!;

        await Assert.That((string?)root["format"]).IsEqualTo("dmp.proposal/1");
        await Assert.That((string?)root["changes"]![0]!["state"]).IsEqualTo("accepted");
        await Assert.That((string?)root["intents"]![0]!["cohesion"]).IsEqualTo("divisible");
        await Assert.That((string?)root["changes"]![0]!["origin"]!["edit"]!["occurrence"]).IsEqualTo("all");
        await Assert.That((string?)JsonNode.Parse(ProposalJson.Serialize(Proposal.FromChanges("x", [], [])))!["base"]!["hash"]).IsEqualTo(Proposal.FromChanges("x", [], []).BaseHash);
    }

    [Test]
    public async Task RoundTripAfterARebaseAndOfAnAttributedBase()
    {
        var round1 = ProposalTests.Example(new ProposalOptions { Id = "r1" }).Accept("c1");
        var next = Proposal.FromChanges(round1.Render(PendingPolicy.AsBase), [ProposalTests.I2], [new ProposedChange("n1", "i2", 0, 3, "A")], new ProposalOptions { Id = "r2" });
        var rebased = ProposalTests.Example().Rebase(ProposalTests.Base + " Net.").Proposal;

        await Assert.That(next.Render(PendingPolicy.AsBase).Spans.Length).IsNotEqualTo(1);
        await Assert.That(ProposalJson.Deserialize(ProposalJson.Serialize(next))).IsEqualTo(next);
        await Assert.That(ProposalJson.Deserialize(ProposalJson.Serialize(rebased))).IsEqualTo(rebased);
    }

    [Test]
    public async Task RoundTripOfAHybridProposal()
    {
        var p = Proposal.FromText("The Buyer shall pay within 30 days.", "The Customer shall pay within 45 days.",
            [new Intent("i1", "x")], [new AgentEdit("i1", "Buyer", "Customer"), new AgentEdit("i1", "Seller", "Vendor")]);

        await Assert.That(ProposalJson.Deserialize(ProposalJson.Serialize(p))).IsEqualTo(p);
    }

    [Test]
    public async Task UnresolvedInvariant()
    {
        var p = ProposalTests.Example().WithBrief(Brief.Empty with { Invariants = [new NamedInvariant("no-new-parties")] });
        var json = ProposalJson.Serialize(p);

        var loaded = ProposalJson.Deserialize(json);

        var violation = await Assert.That(loaded.Review().Violations).HasSingleItem();
        await Assert.That(violation.Kind).IsEqualTo(ViolationKind.CheckFailed);
        await Assert.That(violation.RuleName).IsEqualTo("no-new-parties");
        await Assert.That((await Assert.That(loaded.Brief.Invariants).HasSingleItem()).Name).IsEqualTo("no-new-parties");
        await Assert.That(ProposalJson.Serialize(loaded)).IsEqualTo(json);
    }

    [Test]
    public async Task ResolvedInvariant()
    {
        var invariant = new NamedInvariant("no-new-parties");
        var json = ProposalJson.Serialize(ProposalTests.Example().WithBrief(Brief.Empty with { Invariants = [invariant] }));

        var loaded = ProposalJson.Deserialize(json, name => name == "no-new-parties" ? invariant : null);

        await Assert.That((await Assert.That(loaded.Brief.Invariants).HasSingleItem())).IsSameReferenceAs(invariant);
        await Assert.That(loaded.Review().Violations).IsEmpty();
    }

    [Test]
    public async Task TamperedBase()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["base"]!["text"] = "The Buyer shall pay within 31 days.";

        var e = Assert.ThrowsExactly<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        await Assert.That(e.Message).StartsWith("$.base.hash");
    }

    [Test]
    [Arguments("dmp.proposal/2")]
    [Arguments("dmp.proposal/17")]
    public void NewerFormat(string format)
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["format"] = format;

        Assert.ThrowsExactly<NotSupportedException>(() => ProposalJson.Deserialize(root.ToJsonString()));
    }

    [Test]
    [Arguments("{}")]
    [Arguments("""{"format":"something/1"}""")]
    [Arguments("""{"format":"dmp.proposal/x"}""")]
    [Arguments("""{"format":"dmp.proposal/0"}""")]
    [Arguments("[]")]
    [Arguments("null")]
    [Arguments("not json")]
    public void NotAProposal(string json)
        => Assert.ThrowsExactly<InvalidDataException>(() => ProposalJson.Deserialize(json));

    [Test]
    public async Task UnknownPropertiesAreIgnored()
    {
        var p = Rich();
        var root = JsonNode.Parse(ProposalJson.Serialize(p))!;
        root["addedLater"] = new JsonObject { ["x"] = 1 };
        root["changes"]![0]!["review"] = "later";
        root["intents"]![1]!["tags"] = new JsonArray("a", "b");

        await Assert.That(ProposalJson.Deserialize(root.ToJsonString())).IsEqualTo(p);
    }

    [Test]
    [Arguments("$.changes[1]", "changes", 1, "start", -1)]
    [Arguments("$.changes[1].id", "changes", 1, "id", "c1")]
    [Arguments("$.changes[0].intentId", "changes", 0, "intentId", "nope")]
    [Arguments("$.changes[1].state", "changes", 1, "state", "maybe")]
    [Arguments("$.changes[1].newText", "changes", 1, "newText", null)]
    [Arguments("$.changes[0].association", "changes", 0, "association", "sideways")]
    [Arguments("$.intents[0].id", "intents", 0, "id", null)]
    [Arguments("$.changes[1]", "changes", 1, "start", 1000)]
    public async Task InvalidStructure(string path, string list, int index, string property, object? value)
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root[list]![index]![property] = value switch
        {
            null => null,
            int n => JsonValue.Create(n),
            string s => JsonValue.Create(s),
            _ => throw new ArgumentException("value"),
        };

        var e = Assert.ThrowsExactly<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        await Assert.That(e.Message).StartsWith(path);
    }

    [Test]
    public async Task OverlappingChanges()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["changes"]![1]!["start"] = 5;

        var e = Assert.ThrowsExactly<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        await Assert.That(e.Message).StartsWith("$.changes");
    }

    [Test]
    public async Task AWrongValueTypeGivesItsPath()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["changes"]![1]!["start"] = "five";

        var e = Assert.ThrowsExactly<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        await Assert.That(e.Message).StartsWith("$.changes[1].start");
    }

    [Test]
    public async Task AModifiedChangeNeedsItsText()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example().Modify("c2", "40")))!;
        root["changes"]![1]!.AsObject().Remove("modifiedText");

        var e = Assert.ThrowsExactly<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        await Assert.That(e.Message).StartsWith("$.changes[1].modifiedText");
    }

    [Test]
    public void ArgumentValidation()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ProposalJson.Serialize(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ProposalJson.Deserialize(null!));
    }

    private sealed class NamedInvariant(string name) : IInvariant
    {
        public string Name => name;

        public IEnumerable<InvariantViolation> Check(InvariantContext context) => [];
    }
}
