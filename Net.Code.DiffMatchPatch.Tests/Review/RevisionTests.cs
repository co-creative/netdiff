#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class RevisionTests
{
    private const string Base = "The Buyer shall pay within 30 days. The Seller delivers the goods.";

    private static readonly DecisionMetadata Ann = new("ann", new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero));

    private static readonly Intent[] Intents = [new("i1", "Rename") { Cohesion = Cohesion.Divisible }, new("i2", "Shorter term")];

    /// <summary>c1: Buyer to Customer and c3: Seller to Supplier of i1, c2: 30 to 14 of i2.</summary>
    private static Proposal Example(params AgentEdit[] more) => Proposal.FromEdits(
        Base,
        Intents,
        [new AgentEdit("i1", "Buyer", "Customer"), new AgentEdit("i2", "30 days", "14 days"), new AgentEdit("i1", "Seller", "Supplier"), .. more],
        proposalOptions: new ProposalOptions { Id = "p" });

    private static AgentEdit Softer => new("i2", "30 days", "a reasonable period") { Before = "within " };

    private static Proposal RoundTrip(Proposal proposal) => ProposalJson.Deserialize(ProposalJson.Serialize(proposal));

    [Test]
    public async Task AskOnAnIntent()
    {
        var p = Example().RequestRevision("i2", "Softer wording", Ann);

        var request = await Assert.That(p.RevisionRequests).HasSingleItem();
        await Assert.That((request.TargetId, request.IntentId, request.ChangeId, request.Comment)).IsEqualTo(("i2", "i2", null, "Softer wording"));
        await Assert.That(request.Metadata).IsEqualTo(Ann);
        await Assert.That(p.GetChange("c2").State).IsEqualTo(ChangeState.Pending);
        await Assert.That(p.Changes.SequenceEqual(Example().Changes)).IsTrue();
        await Assert.That(p).IsNotEqualTo(Example());
    }

    [Test]
    public async Task AskingAgainReplacesTheRequestAndWithdrawingRemovesIt()
    {
        var p = Example().RequestRevision("i2", "Softer").RequestRevision("c1", "Another word").RequestRevision("i2", "Even softer");

        await Assert.That(p.RevisionRequests.Select(r => (r.TargetId, r.Comment))).IsEquivalentTo([("c1", "Another word"), ("i2", "Even softer")], CollectionOrdering.Matching);
        await Assert.That(p.WithdrawRevision("c1").WithdrawRevision("i2")).IsEqualTo(Example());
        await Assert.That(p.WithdrawRevision("i1")).IsSameReferenceAs(p);
    }

    [Test]
    public async Task AskOnAnAcceptedChange()
    {
        var p = Example().Accept("c1");

        await Assert.That(p.CanRequestRevision("c1", out var reason)).IsFalse();
        await Assert.That(reason).Contains("reopen the change");
        var e = Assert.ThrowsExactly<InvalidOperationException>(() => p.RequestRevision("c1", "Again"));
        await Assert.That(e.Message).IsEqualTo(reason);
        await Assert.That(p.CanRequestRevision("i1", out _)).IsTrue();
        await Assert.That(p.AcceptIntent("i1").CanRequestRevision("i1", out var intentReason)).IsFalse();
        await Assert.That(intentReason).Contains("reopen");
        await Assert.That(p.Reopen("c1").CanRequestRevision("c1", out _)).IsTrue();
    }

    [Test]
    public void InvalidArguments()
    {
        var p = Example().RequestRevision("i2", "Softer");

        Assert.ThrowsExactly<ArgumentNullException>(() => p.RequestRevision(null!, "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => p.RequestRevision("i2", null!));
        Assert.ThrowsExactly<ArgumentException>(() => p.RequestRevision("i2", " "));
        Assert.ThrowsExactly<ArgumentException>(() => p.RequestRevision("nope", "x"));
        Assert.ThrowsExactly<ArgumentException>(() => p.WithdrawRevision("nope"));
        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("nope", [Softer]));
        Assert.ThrowsExactly<ArgumentNullException>(() => p.Revise("i2", null!));
        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("i2", []));
        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("i2", [null!]));
        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("i2", [new AgentEdit("i1", "30 days", "x")]));
        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("i2", [Softer with { Id = "x" }, Softer with { Id = "x" }]));
        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("i2", [new AgentEdit("i2", "30 days", "30 days")]));
    }

    [Test]
    public async Task ADecisionWithdrawsTheRequest()
    {
        var p = Example().RequestRevision("i2", "Softer").RequestRevision("i1", "Other names").RequestRevision("c1", "Another word");

        await Assert.That(p.AcceptIntent("i2").RevisionRequests.Select(r => r.TargetId)).IsEquivalentTo(["i1", "c1"], CollectionOrdering.Matching);
        await Assert.That(p.Modify("c1", "Client").RevisionRequests.Select(r => r.TargetId)).IsEquivalentTo(["i2", "i1"], CollectionOrdering.Matching);
        await Assert.That(p.Reject("c1").Accept("c3").RevisionRequests.Select(r => r.TargetId)).IsEquivalentTo(["i2"], CollectionOrdering.Matching);
        await Assert.That(p.RejectIntent("i1").ReopenIntent("i1").RevisionRequests).HasSingleItem();
        await Assert.That(p.Split("i2").RevisionRequests.Length).IsEqualTo(3);
    }

    [Test]
    public async Task ChoosingAnAlternativeWithdrawsTheRequestAboutTheOther()
    {
        var p = Choice().RequestRevision("i2", "Softer");

        await Assert.That(p.Choose(p.Changes.Single(c => c.IntentId == "i1").Id).RevisionRequests).IsEmpty();
    }

    [Test]
    public async Task OtherDecisionsSurviveAnAnswer()
    {
        var asked = Example().AcceptIntent("i1", Ann).RequestRevision("i2", "Softer wording");

        var p = asked.Revise("i2", [Softer]);

        await Assert.That(p.RevisionRequests).IsEmpty();
        await Assert.That(p.UnanchoredEdits).IsEmpty();
        await Assert.That(p.GetChange("c1")).IsEqualTo(asked.GetChange("c1"));
        await Assert.That(p.GetChange("c1").Decision).IsEqualTo(Ann);
        var revised = await Assert.That(p.Changes.Where(c => c.IntentId == "i2")).HasSingleItem();
        await Assert.That((revised!.Id, revised.State, revised.NewText)).IsEqualTo(("c4", ChangeState.Pending, "a reasonable period"));
        await Assert.That(revised.Origin!.EditId).IsEqualTo("e4");
        await Assert.That(asked.GetChange("c2").NewText).IsEqualTo("14");
    }

    [Test]
    public async Task OnlyTheUndecidedChangesOfAnIntentAreReplaced()
    {
        var p = Example().Accept("c1", Ann).RequestRevision("i1", "Vendor").Revise("i1", [new AgentEdit("i1", "Seller", "Vendor")]);

        await Assert.That(p.Changes.Select(c => (c.Id, c.State, c.NewText))).IsEquivalentTo(
            [("c1", ChangeState.Accepted, "Customer"), ("c2", ChangeState.Pending, "14"), ("c4", ChangeState.Pending, "Vendor")],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task AnAtomicIntentIsRevisedAsAWholeOrOneChangeOfIt()
    {
        var p = Example(new AgentEdit("i2", "goods", "wares")).RequestRevision("i2", "Softer").RequestRevision("c4", "Not this word");

        var one = p.Revise("c4", [new AgentEdit("c4", "goods", "items")]);
        await Assert.That(one.RevisionRequests.Select(r => r.TargetId)).IsEquivalentTo(["i2"]);
        await Assert.That(one.Changes.Where(c => c.IntentId == "i2").Select(c => (c.Id, c.NewText))).IsEquivalentTo([("c2", "14"), ("c5", "items")], CollectionOrdering.Matching);
        await Assert.That(one.CanAccept("c5", out _)).IsFalse();

        // The request about c4 goes with c4.
        var whole = p.Revise("i2", [Softer]);
        await Assert.That(whole.RevisionRequests).IsEmpty();
        await Assert.That(whole.Changes.Where(c => c.IntentId == "i2").Select(c => c.Id)).IsEquivalentTo(["c5"]);
        await Assert.That(whole.AcceptIntent("i2").Apply()).Contains("within a reasonable period.");
    }

    [Test]
    public async Task ReviseWithoutARequestIsRefused()
    {
        var p = Example().RequestRevision("i2", "Softer");

        Assert.ThrowsExactly<InvalidOperationException>(() => Example().Revise("i2", [Softer]));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Revise("c2", [Softer]));
        Assert.ThrowsExactly<InvalidOperationException>(() => p.Revise("i2", [Softer]).Revise("i2", [Softer]));
        await Assert.That(p.RevisionRequests).HasSingleItem();
    }

    [Test]
    public async Task AnOverlappingAnswerIsUnanchoredAndCanBeCorrected()
    {
        var p = Example().RequestRevision("i2", "Softer").Revise("i2", [new AgentEdit("i2", "Buyer shall pay within 30 days", "Client pays soon")]);

        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That((unanchored.Reason, unanchored.OverlapsChangeId, unanchored.Edit.Id)).IsEqualTo((UnanchoredReason.Overlaps, "c1", "e4"));
        await Assert.That(p.Changes.Select(c => c.Id)).IsEquivalentTo(["c1", "c3"], CollectionOrdering.Matching);
        await Assert.That(p.RevisionRequests).IsEmpty();

        // Not c2, though no change has that id now: a link or a note about c2 is about the removed change.
        var corrected = RoundTrip(p).Reanchor([Softer with { Id = "e4" }]);
        await Assert.That(corrected.Changes.Single(c => c.IntentId == "i2").Id).IsEqualTo("c4");
    }

    [Test]
    public async Task IdsAreNeverUsedAgain()
    {
        var p = Example();
        foreach (var expected in new[] { "c4", "c5", "c6" })
        {
            p = RoundTrip(p.RequestRevision("i2", "Again")).Revise("i2", [Softer]);
            await Assert.That(p.Changes.Single(c => c.IntentId == "i2").Id).IsEqualTo(expected);
        }

        var rebased = p.RequestRevision("i2", "Again").Revise("i2", [new AgentEdit("i2", "60 days", "90 days")]).Rebase(Base + " 60 days.").Proposal;
        await Assert.That(rebased.Changes.Single(c => c.IntentId == "i2").Id).IsEqualTo("c7");
    }

    [Test]
    public async Task AnUnansweredEditIsNotMixedUpWithAnAnswer()
    {
        var p = Example(new AgentEdit("i1", "Vendor", "Supplier")).RequestRevision("i2", "Softer");

        var revised = p.Revise("i2", [new AgentEdit("i2", "31 days", "soon")]);

        await Assert.That(revised.UnanchoredEdits.Select(u => u.Edit.Id!)).IsEquivalentTo(["e4", "e5"], CollectionOrdering.Matching);
        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("i2", [Softer with { Id = "e4" }]));
    }

    private static Proposal Choice() => Proposal.FromEdits(Base, Intents,
        [new AgentEdit("i1", "30 days", "45 days") { ChoiceKey = "term" }, new AgentEdit("i2", "30 days", "14 days") { ChoiceKey = "term" }]);

    [Test]
    [Arguments(null)]
    [Arguments("term")]
    public async Task ARevisedAlternativeStaysAnAlternative(string? key)
    {
        var p = Choice().RequestRevision("i2", "Softer").Revise("i2", [Softer with { ChoiceKey = key }]);

        await Assert.That(p.UnanchoredEdits).IsEmpty();
        var group = await Assert.That(p.ChoiceGroups).HasSingleItem();
        await Assert.That(group.ChangeIds.Length).IsEqualTo(2);
        await Assert.That(p.Choose(p.Changes.Single(c => c.IntentId == "i2").Id).Apply()).Contains("within a reasonable period.");
    }

    [Test]
    public async Task AnAlternativeLeftAloneIsAPlainChange()
    {
        var p = Choice().RequestRevision("i2", "Elsewhere").Revise("i2", [new AgentEdit("i2", "goods", "wares")]);

        await Assert.That(p.ChoiceGroups).IsEmpty();
        await Assert.That(p.Changes.Select(c => c.ChoiceKey).OfType<string>()).IsEmpty();
        await Assert.That(p.AcceptIntent("i1").AcceptIntent("i2").Apply()).Contains("45 days").And.Contains("wares");
    }

    [Test]
    public async Task AChangeWithoutAnIntentIsRevisedByItsId()
    {
        var p = Proposal.FromText(Base, Base.Replace("30", "14", StringComparison.Ordinal), [], []).RequestRevision("c1", "Why? Leave it at 30 or explain");

        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("c1", [new AgentEdit("i1", "30", "20")]));
        var failed = p.Revise("c1", [new AgentEdit("c1", "31", "20")]);
        var revised = RoundTrip(failed).Reanchor([new AgentEdit("c1", "30", "20") { Id = "e1" }]);

        await Assert.That(failed.Changes).IsEmpty();
        await Assert.That((await Assert.That(revised.Changes).HasSingleItem()).IntentId).IsNull();
        await Assert.That(revised.Unclaimed.Select(c => c.Id)).IsEquivalentTo(["c2"]);
        await Assert.That(revised.Review().Items).HasSingleItem();
    }

    private static RevisedReason Softened => new("Softer term") { Rationale = "Asked by the reviewer." };

    [Test]
    public async Task AnAnswerReplacesTheReasonAndTheEarlierOneIsKept()
    {
        var p = Example().Accept("c1").RequestRevision("i2", "Softer").Revise("i2", [Softer], Softened);

        await Assert.That(p.Intents[0]).IsEqualTo(Intents[0]);
        await Assert.That((p.Intents[1].Description, p.Intents[1].Rationale)).IsEqualTo(("Softer term", "Asked by the reviewer."));
        await Assert.That(p.Intents[1].EarlierReasons).IsEquivalentTo([new RevisedReason("Shorter term")]);
        await Assert.That(p.GetChange("c1").State).IsEqualTo(ChangeState.Accepted);

        // A second time, about the change: the reason is that of its intent.
        var change = p.Changes.Single(c => c.IntentId == "i2").Id;
        var again = p.RequestRevision(change, "Shorter").Revise(change, [Softer with { Replace = "soon" }], new RevisedReason("Soon"));
        await Assert.That(again.Intents[1].EarlierReasons).IsEquivalentTo([new RevisedReason("Shorter term"), Softened], CollectionOrdering.Matching);
        await Assert.That(again.Intents[1].Rationale).IsNull();
    }

    [Test]
    public async Task WithoutANewReasonNothingIsKept()
    {
        var p = Example().RequestRevision("i2", "Softer");

        await Assert.That(p.Revise("i2", [Softer]).Intents.SequenceEqual(Intents)).IsTrue();
        await Assert.That(p.Revise("i2", [Softer], new RevisedReason("Shorter term"))).IsEqualTo(p.Revise("i2", [Softer]));
    }

    [Test]
    [Arguments(ChangeState.Accepted)]
    [Arguments(ChangeState.Modified)]
    [Arguments(ChangeState.Rejected)]
    public async Task TheReasonOfADecisionStays(ChangeState state)
    {
        var p = Example();
        p = state switch { ChangeState.Accepted => p.Accept("c1"), ChangeState.Modified => p.Modify("c1", "Client"), _ => p.Reject("c1") };
        p = p.RequestRevision("i1", "Another word");
        AgentEdit[] answer = [new("i1", "Seller", "Vendor")];

        var refused = Assert.ThrowsExactly<InvalidOperationException>(() => p.Revise("i1", answer, new RevisedReason("Other names")));
        await Assert.That(refused.Message).Contains("'c1'").And.Contains("keep the reason").And.Contains("reopen");
        await Assert.That(p.Revise("i1", answer, new RevisedReason("Rename")).Intents.SequenceEqual(Intents)).IsTrue();
        await Assert.That(p.GetRevisionFeedback()).DoesNotContain("the reason of");
    }

    [Test]
    public void AChangeWithoutAnIntentHasNoReason()
    {
        var p = Proposal.FromText("a b", "a c", [], []).RequestRevision("c1", "Other");

        Assert.ThrowsExactly<ArgumentException>(() => p.Revise("c1", [new AgentEdit("c1", "b", "d")], new RevisedReason("x")));
        Assert.ThrowsExactly<ArgumentNullException>(() => new RevisedReason(null!));
    }

    [Test]
    public async Task EarlierReasonsAreKept()
    {
        var p = Example().RequestRevision("i2", "Softer").Revise("i2", [Softer], Softened);
        RevisedReason[] earlier = [new("Shorter term")];

        await Assert.That(RoundTrip(p)).IsEqualTo(p);
        await Assert.That(p.Rebase("New. " + Base).Proposal.Intents[1].EarlierReasons).IsEquivalentTo(earlier);
        await Assert.That(p.WithIdPrefix("b-").Intents[1].EarlierReasons).IsEquivalentTo(earlier);
        await Assert.That(p.Merge(Example().WithIdPrefix("b-")).Proposal.GetIntent("i2").EarlierReasons).IsEquivalentTo(earlier);
        await Assert.That(ProposalJson.Serialize(Example())).DoesNotContain("earlierReasons");
        var error = Assert.Throws<Exception>(() => ProposalJson.Deserialize(ProposalJson.Serialize(p).Replace("\"description\":\"Shorter term\"", "\"rationale\":\"x\"", StringComparison.Ordinal)));
        await Assert.That(error.Message).Contains("$.intents[1].earlierReasons[0].description");
    }

    [Test]
    public async Task FeedbackAsText()
    {
        var p = Example(new AgentEdit("i2", "The Seller", "The\n\"Seller\"") { ChoiceKey = null, Before = "nowhere " })
            .RequestRevision("i2", "Softer wording,\nplease").RequestRevision("c1", "Use \"Client\"");

        await Assert.That(p.GetRevisionFeedback()).IsEqualTo("""
            2 revisions were asked for. The new edits you send for a request replace all of its changes. Make them on the text as it is, without the proposed changes.

            Intent i2: "Softer wording,\nplease"
              change c2, line 1, column 28: "30" -> "14"
              To answer: send edits with "intentId": "i2", and the reason of i2, changed where it no longer fits. It is now: "Shorter term".

            Change c1: "Use \"Client\""
              change c1, line 1, column 5: "Buyer" -> "Customer"
              To answer: send edits with "intentId": "c1", and the reason of i1, changed where it no longer fits. It is now: "Rename".

            """.ReplaceLineEndings("\n"));
    }

    [Test]
    public async Task FeedbackAsJson()
    {
        var p = Choice().RequestRevision("i2", "Softer", Ann);

        await Assert.That(p.GetRevisionFeedbackJson()).IsEqualTo(
            """{"revisionRequests":[{"target":"i2","intentId":"i2","comment":"Softer","by":"ann","changes":[{"id":"c2","line":1,"column":28,"old":"30","new":"14","choiceKey":"term"}]}]}""");
    }

    [Test]
    public async Task NoFeedbackWithoutRequests()
    {
        await Assert.That(Example().GetRevisionFeedback()).IsEqualTo("");
        await Assert.That(Example().GetRevisionFeedbackJson()).IsEqualTo("""{"revisionRequests":[]}""");
    }

    [Test]
    public async Task ReanchorKeepsRequests()
    {
        var p = Example(new AgentEdit("i1", "Vendor", "Supplier")).RequestRevision("i2", "Softer").Reanchor([new AgentEdit("i1", "goods", "wares") { Id = "e4" }]);

        await Assert.That(p.RevisionRequests).HasSingleItem();
        await Assert.That(p.Changes.Length).IsEqualTo(4);
    }

    [Test]
    public async Task RebaseKeepsTheRequestAndTheAnswerReplacesAStaleChange()
    {
        var asked = Example().RequestRevision("i2", "Softer").RequestRevision("i1", "Other names");

        var stale = asked.Rebase(Base.Replace("30 days", "two weeks", StringComparison.Ordinal)).Proposal;
        await Assert.That(stale.GetChange("c2").State).IsEqualTo(ChangeState.Stale);
        await Assert.That(stale.RevisionRequests.SequenceEqual(asked.RevisionRequests)).IsTrue();
        await Assert.That(stale.GetRevisionFeedback()).Contains("out of date");
        await Assert.That(RoundTrip(stale)).IsEqualTo(stale);

        var answered = stale.Revise("i2", [new AgentEdit("i2", "two weeks", "a reasonable period")]);
        await Assert.That(answered.AcceptIntent("i2").Apply()).Contains("within a reasonable period.");

        await Assert.That(stale.Reject("c2").RevisionRequests.Select(r => r.TargetId)).IsEquivalentTo(["i1"]);
        var applied = asked.Rebase(Base.Replace("30", "14", StringComparison.Ordinal)).Proposal;
        await Assert.That(applied.RevisionRequests.Select(r => r.TargetId)).IsEquivalentTo(["i1"]);
    }

    [Test]
    public async Task PrefixedIdsKeepTheirRequests()
    {
        var p = Example().RequestRevision("i2", "Again").Revise("i2", [new AgentEdit("i2", "31 days", "soon")])
            .RequestRevision("c1", "Another word").RequestRevision("i1", "Other names").WithIdPrefix("b-");

        await Assert.That(p.RevisionRequests.Select(r => (r.IntentId, r.ChangeId))).IsEquivalentTo(new (string?, string?)[] { (null, "b-c1"), ("b-i1", null) }, CollectionOrdering.Matching);
        await Assert.That(RoundTrip(p)).IsEqualTo(p);
        await Assert.That(p.Revise("b-c1", [new AgentEdit("b-i1", "Buyer", "Client")]).Changes.Length).IsEqualTo(2);
    }

    [Test]
    public async Task MergeKeepsTheRequestsOfBoth()
    {
        // The other proposes the same for Buyer and Seller, and another term.
        var other = Proposal.FromEdits(Base, Intents, [new AgentEdit("i1", "Buyer", "Customer"), new AgentEdit("i1", "Seller", "Supplier"), new AgentEdit("i2", "30 days", "60 days")])
            .WithIdPrefix("b-")
            .RequestRevision("b-i1", "Other names").RequestRevision("b-i2", "Shorter");
        var mine = Example().Accept("c3").RequestRevision("i2", "Softer");

        var merged = mine.Merge(other).Proposal;

        await Assert.That(merged.RevisionRequests.Select(r => (r.TargetId, r.Comment))).IsEquivalentTo([("i2", "Softer"), ("c1", "Other names"), ("b-i2", "Shorter")], CollectionOrdering.Matching);
        await Assert.That(RoundTrip(merged)).IsEqualTo(merged);
    }

    [Test]
    public async Task StoredRequestsRoundTrip()
    {
        var p = Example().RequestRevision("i2", "Softer", Ann).RequestRevision("c1", "Another word");

        await Assert.That(RoundTrip(p)).IsEqualTo(p);
        await Assert.That(RoundTrip(p).RevisionRequests.SequenceEqual(p.RevisionRequests)).IsTrue();
        await Assert.That(ProposalJson.Serialize(Example())).DoesNotContain("revisionRequests").And.DoesNotContain("retiredChanges");
    }

    [Test]
    [Arguments("$.revisionRequests[0].intentId", """{ "intentId": "nope", "comment": "x" }""")]
    [Arguments("$.revisionRequests[0].changeId", """{ "changeId": "nope", "comment": "x" }""")]
    [Arguments("$.revisionRequests[0].comment", """{ "changeId": "c1" }""")]
    [Arguments("$.revisionRequests[0]", """{ "changeId": "c1", "intentId": "i1", "comment": "x" }""")]
    [Arguments("$.revisionRequests[0]", """{ "comment": "x" }""")]
    [Arguments("$.revisionRequests[0]", """{ "changeId": "c3", "comment": "x" }""")]
    public async Task AnInvalidRequestIsReportedWithItsPath(string path, string request)
    {
        var root = JsonNode.Parse(ProposalJson.Serialize(Example().Accept("c3")))!;
        root["revisionRequests"] = new JsonArray(JsonNode.Parse(request));

        var e = Assert.ThrowsExactly<InvalidDataException>(() => ProposalJson.Deserialize(root.ToJsonString()));

        await Assert.That(e.Message).StartsWith(path + ":");
    }
}
