#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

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

    [Fact]
    public void RoundTrip()
    {
        var p = Rich();
        Assert.NotEmpty(p.UnanchoredEdits);
        Assert.NotEmpty(p.ChoiceGroups);

        var json = ProposalJson.Serialize(p);
        var q = ProposalJson.Deserialize(json);

        Assert.Equal(p, q);
        Assert.Equal(p.Changes.AsEnumerable(), q.Changes.AsEnumerable());
        Assert.Equal(p.UnanchoredEdits.AsEnumerable(), q.UnanchoredEdits.AsEnumerable());
        Assert.Equal(p.Brief.Preserve.AsEnumerable(), q.Brief.Preserve.AsEnumerable());
        Assert.Equal(p.Render(PendingPolicy.AsProposed), q.Render(PendingPolicy.AsProposed));
        Assert.Equal(json, ProposalJson.Serialize(q));
    }

    [Fact]
    public void TheFormatIsCamelCaseWithStringEnums()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(Rich()))!;

        Assert.Equal("dmp.proposal/1", (string?)root["format"]);
        Assert.Equal("accepted", (string?)root["changes"]![0]!["state"]);
        Assert.Equal("divisible", (string?)root["intents"]![0]!["cohesion"]);
        Assert.Equal("all", (string?)root["changes"]![0]!["origin"]!["edit"]!["occurrence"]);
        Assert.Equal(Proposal.FromChanges("x", [], []).BaseHash, (string?)JsonNode.Parse(ProposalJson.Serialize(Proposal.FromChanges("x", [], [])))!["base"]!["hash"]);
    }

    [Fact]
    public void RoundTripAfterARebaseAndOfAnAttributedBase()
    {
        var round1 = ProposalTests.Example(new ProposalOptions { Id = "r1" }).Accept("c1");
        var next = Proposal.FromChanges(round1.Render(PendingPolicy.AsBase), [ProposalTests.I2], [new ProposedChange("n1", "i2", 0, 3, "A")], new ProposalOptions { Id = "r2" });
        var rebased = ProposalTests.Example().Rebase(ProposalTests.Base + " Net.").Proposal;

        Assert.NotEqual(1, next.Render(PendingPolicy.AsBase).Spans.Length);
        Assert.Equal(next, ProposalJson.Deserialize(ProposalJson.Serialize(next)));
        Assert.Equal(rebased, ProposalJson.Deserialize(ProposalJson.Serialize(rebased)));
    }

    [Fact]
    public void RoundTripOfAHybridProposal()
    {
        var p = Proposal.FromText("The Buyer shall pay within 30 days.", "The Customer shall pay within 45 days.",
            [new Intent("i1", "x")], [new AgentEdit("i1", "Buyer", "Customer"), new AgentEdit("i1", "Seller", "Vendor")]);

        Assert.Equal(p, ProposalJson.Deserialize(ProposalJson.Serialize(p)));
    }

    [Fact]
    public void UnresolvedInvariant()
    {
        var p = ProposalTests.Example().WithBrief(Brief.Empty with { Invariants = [new NamedInvariant("no-new-parties")] });
        var json = ProposalJson.Serialize(p);

        var loaded = ProposalJson.Deserialize(json);

        var violation = Assert.Single(loaded.Review().Violations);
        Assert.Equal(ViolationKind.CheckFailed, violation.Kind);
        Assert.Equal("no-new-parties", violation.RuleName);
        Assert.Equal("no-new-parties", Assert.Single(loaded.Brief.Invariants).Name);
        Assert.Equal(json, ProposalJson.Serialize(loaded));
    }

    [Fact]
    public void ResolvedInvariant()
    {
        var invariant = new NamedInvariant("no-new-parties");
        var json = ProposalJson.Serialize(ProposalTests.Example().WithBrief(Brief.Empty with { Invariants = [invariant] }));

        var loaded = ProposalJson.Deserialize(json, name => name == "no-new-parties" ? invariant : null);

        Assert.Same(invariant, Assert.Single(loaded.Brief.Invariants));
        Assert.Empty(loaded.Review().Violations);
    }

    [Fact]
    public void TamperedBase()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["base"]!["text"] = "The Buyer shall pay within 31 days.";

        var e = Assert.Throws<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        Assert.StartsWith("$.base.hash", e.Message);
    }

    [Theory]
    [InlineData("dmp.proposal/2")]
    [InlineData("dmp.proposal/17")]
    public void NewerFormat(string format)
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["format"] = format;

        Assert.Throws<NotSupportedException>(() => ProposalJson.Deserialize(root.ToJsonString()));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"format":"something/1"}""")]
    [InlineData("""{"format":"dmp.proposal/x"}""")]
    [InlineData("""{"format":"dmp.proposal/0"}""")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("not json")]
    public void NotAProposal(string json)
        => Assert.Throws<InvalidDataException>(() => ProposalJson.Deserialize(json));

    [Fact]
    public void UnknownPropertiesAreIgnored()
    {
        var p = Rich();
        var root = JsonNode.Parse(ProposalJson.Serialize(p))!;
        root["addedLater"] = new JsonObject { ["x"] = 1 };
        root["changes"]![0]!["review"] = "later";
        root["intents"]![1]!["tags"] = new JsonArray("a", "b");

        Assert.Equal(p, ProposalJson.Deserialize(root.ToJsonString()));
    }

    [Theory]
    [InlineData("$.changes[1]", "changes", 1, "start", -1)]
    [InlineData("$.changes[1].id", "changes", 1, "id", "c1")]
    [InlineData("$.changes[0].intentId", "changes", 0, "intentId", "nope")]
    [InlineData("$.changes[1].state", "changes", 1, "state", "maybe")]
    [InlineData("$.changes[1].newText", "changes", 1, "newText", null)]
    [InlineData("$.changes[0].association", "changes", 0, "association", "sideways")]
    [InlineData("$.intents[0].id", "intents", 0, "id", null)]
    [InlineData("$.changes[1]", "changes", 1, "start", 1000)]
    public void InvalidStructure(string path, string list, int index, string property, object? value)
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root[list]![index]![property] = value switch
        {
            null => null,
            int n => JsonValue.Create(n),
            string s => JsonValue.Create(s),
            _ => throw new ArgumentException("value"),
        };

        var e = Assert.Throws<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        Assert.StartsWith(path, e.Message);
    }

    [Fact]
    public void OverlappingChanges()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["changes"]![1]!["start"] = 5;

        var e = Assert.Throws<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        Assert.StartsWith("$.changes", e.Message);
    }

    [Fact]
    public void AWrongValueTypeGivesItsPath()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example()))!;
        root["changes"]![1]!["start"] = "five";

        var e = Assert.Throws<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        Assert.StartsWith("$.changes[1].start", e.Message);
    }

    [Fact]
    public void AModifiedChangeNeedsItsText()
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(ProposalTests.Example().Modify("c2", "40")))!;
        root["changes"]![1]!.AsObject().Remove("modifiedText");

        var e = Assert.Throws<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));
        Assert.StartsWith("$.changes[1].modifiedText", e.Message);
    }

    [Fact]
    public void ArgumentValidation()
    {
        Assert.Throws<ArgumentNullException>(() => ProposalJson.Serialize(null!));
        Assert.Throws<ArgumentNullException>(() => ProposalJson.Deserialize(null!));
    }

    private sealed class NamedInvariant(string name) : IInvariant
    {
        public string Name => name;

        public IEnumerable<InvariantViolation> Check(InvariantContext context) => [];
    }
}
