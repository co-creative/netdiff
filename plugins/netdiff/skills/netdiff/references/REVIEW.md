<!-- Generated from docs/REVIEW.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Reviewing proposed changes

The review API is for applications where an agent (or a person) proposes changes to a text and someone else decides which to keep. A `Proposal` holds a base text and the changes proposed to it, grouped by the reason for them. The reviewer accepts, rejects or rewrites changes one by one or a whole reason at a time, and the proposal renders the result, with every character traced to the base or to the change that produced it.

The types are in the `Net.Code.DiffMatchPatch.Review` namespace and are experimental: suppress `DMP0001` as [Install](INSTALL.md#the-review-api-is-experimental) explains.

To review the changes to a file without writing a program, use [the netdiff command](CLI.md).

The other review pages:

- [Agent edits](AGENT_EDITS.md): let an agent describe changes as search-and-replace edits, place them in the text, and tell the agent which ones failed.
- [Briefs and the review report](https://co-creative.github.io/netdiff/REVIEW_BRIEF.md): what may change and what must not, checked mechanically, and a report that puts what needs attention first.
- [Rebasing and merging proposals](https://co-creative.github.io/netdiff/REVIEW_REBASE.md): keep a proposal when the base text changes, and combine the proposals of two agents.

## A proposal

A proposal is immutable. `Proposal.FromChanges` creates one from a base text, the intents and the changes; every change starts `Pending`. Each decision returns a new proposal:

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay within 30 days.",
    [new Intent("i1", "Use the defined term Purchaser"), new Intent("i2", "Give the Purchaser more time")],
    [new ProposedChange("c1", "i1", 4, 5, "Purchaser"), new ProposedChange("c2", "i2", 27, 2, "45")]);

var reviewed = proposal.Accept("c1").Reject("c2");

Console.WriteLine(proposal.Preview()); // The Purchaser shall pay within 45 days.
Console.WriteLine(reviewed.Apply()); // The Purchaser shall pay within 30 days.
Console.WriteLine(reviewed.GetChange("c2").State); // Rejected
```

`Preview()` shows the text as proposed: every change that is not rejected. `Apply()` gives the text as decided: only the accepted and modified changes.

## Changes

A `ProposedChange` replaces `Length` characters of the base at `Start` with `NewText`. A change with `Length` 0 is an insertion and one with an empty `NewText` a deletion. Positions are 0-based UTF-16 offsets in the base.

| Property | Meaning |
|---|---|
| `Id` | Unique in the proposal. |
| `IntentId` | The intent the change serves, or `null`. |
| `Start`, `Length`, `End` | The range of the base it replaces. |
| `NewText` | The replacement; for a modified change, the reviewer's text. |
| `ProposedText` | For a modified change, the replacement that was proposed. |
| `Association` | For an insertion, whether it stays with the text before or after it when the base changes. |
| `ChoiceKey` | Changes with the same key are alternatives (see [choice groups](#choice-groups)). |
| `Origin` | For a change made from an [agent edit](AGENT_EDITS.md), the edit and how it was placed. |
| `State` | The decision (below). |
| `Decision` | Who decided, when and why: the `DecisionMetadata` given to the decision. |

Changes may touch but not overlap. `FromChanges` throws `ArgumentException` for two changes that share a character of the base, an insertion strictly inside another change, or two insertions at the same place, because there is no right order for them. Only the changes of a choice group may overlap.

`Proposal.Changes` lists the changes in base order, with their states.

## States

| State | Meaning |
|---|---|
| `Pending` | Not decided. |
| `Accepted` | Accepted as proposed. |
| `Modified` | Accepted with the reviewer's replacement. |
| `Rejected` | Rejected. |
| `Superseded` | Another change of its choice group was chosen. |
| `Stale` | Its place in the base was changed by someone else; it can only be rejected (see [rebasing](https://co-creative.github.io/netdiff/REVIEW_REBASE.md)). |
| `AlreadyApplied` | The base already has the change (after a rebase). |

## Decisions

| Method | Effect |
|---|---|
| `Accept(changeId)` | Accept the change. |
| `Reject(changeId)` | Reject it. |
| `Modify(changeId, newText)` | Accept it with your own replacement. |
| `Choose(changeId)` | Accept one change of a choice group; the others become `Superseded`. |
| `Reopen(changeId)` | Make it pending again. |
| `AcceptIntent`, `RejectIntent`, `ReopenIntent` | The same for every change of an intent. |
| `Split(intentId)` | Let the changes of an atomic intent be decided one by one. |

A decision that breaks a rule of the proposal (below) throws `InvalidOperationException` with the reason. Each method has a `Can...` twin (`CanAccept`, `CanAcceptIntent`, ...) that returns `false` and the same reason instead, for example to disable a button:

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay. The Buyer may terminate.",
    [new Intent("i1", "Use the defined term Purchaser")],
    [new ProposedChange("c1", "i1", 4, 5, "Purchaser"), new ProposedChange("c2", "i1", 25, 5, "Purchaser")]);

Console.WriteLine(proposal.CanAccept("c1", out var reason)); // False
Console.WriteLine(reason);
// The change 'c1' belongs to the atomic intent 'i1', which is decided as a whole; use AcceptIntent, or Split the intent.
Console.WriteLine(proposal.AcceptIntent("i1").Apply()); // The Purchaser shall pay. The Purchaser may terminate.
```

Every decision method takes an optional `DecisionMetadata`: the actor, the time, a comment and free-form properties. It is stored on the decided changes and carried into the rendered text:

```csharp fragment
proposal = proposal.Reject("c2", new DecisionMetadata("ann", DateTimeOffset.UtcNow, "Keep 30 days."));
```

## Revisions

Sometimes a change is almost right. `RequestRevision` asks the agent for a better version of a pending change, or of an intent with pending changes, with a comment. The changes stay pending: you can still decide on them, and then the request is withdrawn. `WithdrawRevision` withdraws it without a decision, and `RevisionRequests` lists the open ones.

`GetRevisionFeedback` writes the requests as text for the agent, and `GetRevisionFeedbackJson` as JSON. `Revise` takes the answer: it replaces the changes of that change or intent by the new edits, and leaves every other change and decision as it was. A new number often needs a new reason: `RevisedReason` replaces the description and rationale of the intent, and the ones it had stay in `EarlierReasons`.

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "The Buyer shall pay within 30 days.",
    [new Intent("i1", "Use the defined term Customer"), new Intent("i2", "Payment term of 14 days")],
    [new AgentEdit("i1", "Buyer", "Customer"), new AgentEdit("i2", "30 days", "14 days")]);

var asked = proposal.AcceptIntent("i1").RequestRevision("i2", "Too strict: make it 21 days.");
Console.WriteLine(asked.RevisionRequests[0].Comment); // Too strict: make it 21 days.

// The agent's answer to asked.GetRevisionFeedback():
var revised = asked.Revise("i2", [new AgentEdit("i2", "30 days", "21 days")], new RevisedReason("Payment term of 21 days"));

Console.WriteLine(revised.Preview()); // The Customer shall pay within 21 days.
Console.WriteLine(revised.GetIntentStatus("i1")); // Accepted
Console.WriteLine(string.Join(", ", revised.Changes.Select(change => change.Id))); // c1, c3
Console.WriteLine(revised.GetIntent("i2").Description); // Payment term of 21 days
Console.WriteLine(revised.GetIntent("i2").EarlierReasons[0].Description); // Payment term of 14 days
```

The new changes are pending and get ids the proposal never used, so that no old decision applies to them. The edits are made on the base text, not on the text with the changes. An edit that cannot be placed is listed in `UnanchoredEdits`, and [`Reanchor`](AGENT_EDITS.md#the-feedback-loop) takes its correction; the changes it was to replace are gone by then. `Revise` without a request throws `InvalidOperationException`, and so does a new reason while a change of the intent is accepted, rewritten or rejected: that was decided on the reason as it is. Requests are kept when a proposal is [stored](#storing-a-proposal), [rebased or merged](https://co-creative.github.io/netdiff/REVIEW_REBASE.md).

## Intents

An `Intent` says why the text changes: "use the defined term Purchaser" with fourteen changes is one decision for the reviewer, not fourteen.

| Property | Meaning |
|---|---|
| `Id`, `Description` | The id the changes name, and what the intent achieves. |
| `Rationale` | Why it is needed. |
| `Cohesion` | `Atomic` (the default): its changes are decided together. `Divisible`: each can be decided on its own. |
| `Requires` | The ids of intents this one depends on. |
| `Producer` | Who proposed it, such as the agent's name. |
| `Within` | The regions it may change (see [intent regions](AGENT_EDITS.md#intent-regions)). |

The rules the proposal enforces:

- The changes of an atomic intent with more than one change are accepted, rejected and reopened together, with `AcceptIntent`, `RejectIntent` and `ReopenIntent`. Accepting nine of fourteen renames is almost always a mistake. A reviewer who wants to anyway calls `Split`, which makes the intent divisible and records who did it in `Intent.SplitBy`. `Modify` is allowed on one change of an accepted atomic intent: the reviewer tweaks one place of a whole they accepted.
- A change can only be accepted when the intents its intent requires are accepted, wholly or partly. An intent that others depend on cannot be rejected or reopened while those have accepted changes.

`GetIntentStatus(intentId)` derives the status of an intent from its changes: `Pending`, `Accepted`, `Rejected`, `Partial` (some accepted, some rejected), `Blocked` (it requires an intent that was rejected) or `Superseded` (all its changes lost to alternatives).

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay within 30 days.",
    [new Intent("i1", "Define the Purchaser"), new Intent("i2", "Give the Purchaser more time") { Requires = ["i1"] }],
    [new ProposedChange("c1", "i1", 4, 5, "Purchaser"), new ProposedChange("c2", "i2", 27, 2, "45")]);

Console.WriteLine(proposal.CanAccept("c2", out _)); // False
var rejected = proposal.Reject("c1");
Console.WriteLine(rejected.GetIntentStatus("i2")); // Blocked
```

## Choice groups

Changes with the same `ChoiceKey` are alternatives: two wordings of the same sentence, or the proposals of two agents for the same place. They may overlap. With nothing chosen, the group renders as the base, even in `Preview()`. `Choose` accepts one and supersedes the others; `Reopen` of the chosen change reopens the whole group.

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay within 30 days.",
    [new Intent("i1", "Longer term"), new Intent("i2", "Much longer term")],
    [new ProposedChange("c1", "i1", 27, 2, "45") { ChoiceKey = "term" }, new ProposedChange("c2", "i2", 27, 2, "60") { ChoiceKey = "term" }]);

Console.WriteLine(proposal.ChoiceGroups[0].ChangeIds.Length); // 2
Console.WriteLine(proposal.Preview()); // The Buyer shall pay within 30 days.
var chosen = proposal.Choose("c2");
Console.WriteLine(chosen.Apply()); // The Buyer shall pay within 60 days.
Console.WriteLine(chosen.GetChange("c1").State); // Superseded
```

## Rendering and provenance

`Render(PendingPolicy)` applies the decisions to the base and returns an `AttributedText`: the text, and spans that say where each part came from. `PendingPolicy.AsBase` leaves pending changes out (`Apply()` is its text), `PendingPolicy.AsProposed` puts them in (`Preview()`).

Each `AttributedSpan` has a `Start`, a `Length` and an `Origin`:

| Origin | Meaning |
|---|---|
| `BaseOrigin(BaseStart)` | Text of the base, from `BaseStart`. |
| `ChangeOrigin(ProposalId, ChangeId, IntentId, State, Decision)` | The new text of a change, with its state and decision metadata. |
| `ExternalOrigin` | Text that came from neither, such as an edit someone made to the base between two rounds. |

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay within 30 days.",
    [new Intent("i1", "Use the defined term Purchaser")],
    [new ProposedChange("c1", "i1", 4, 5, "Purchaser")],
    new ProposalOptions { Id = "round-1" });

var rendered = proposal.Accept("c1", new DecisionMetadata("ann")).Render(PendingPolicy.AsBase);
foreach (var span in rendered.Spans)
{
    var text = rendered.Text.Substring(span.Start, span.Length);
    var origin = span.Origin switch
    {
        ChangeOrigin change => $"{change.ProposalId}/{change.ChangeId} accepted by {change.Decision?.Actor}",
        BaseOrigin b => $"base at {b.BaseStart}",
        _ => "external",
    };
    Console.WriteLine($"'{text}': {origin}");
}
// 'The ': base at 0
// 'Purchaser': round-1/c1 accepted by ann
// ' shall pay within 30 days.': base at 9
```

The rendered text can be the base of the next round. `Proposal.FromChanges`, `FromEdits` and `FromText` take an `AttributedText` as the base, and the spans of the earlier rounds are kept: after three rounds, the text still says which change of which round wrote each word and who accepted it.

## Ids

Ids are ordinal strings. A proposal gets `ProposalOptions.Id`, or a new `Guid` in `"N"` format. Changes made from agent edits get the ids `"c1"`, `"c2"`, ... in base order, and edits without an id `"e1"`, `"e2"`, ... in input order, so the same input gives the same ids.

## Storing a proposal

A review can take days. `ProposalJson.Serialize` writes every part of a proposal as JSON, and `ProposalJson.Deserialize` reads it back, equal to the original:

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay within 30 days.",
    [new Intent("i1", "Give the Buyer more time")],
    [new ProposedChange("c1", "i1", 27, 2, "45")]).Accept("c1");

var json = ProposalJson.Serialize(proposal);
var loaded = ProposalJson.Deserialize(json);

Console.WriteLine(json.StartsWith("""{"format":"dmp.proposal/1",""")); // True
Console.WriteLine(loaded == proposal); // True
```

The document names its format, `"dmp.proposal/1"`; a newer major version throws `NotSupportedException`, and properties a later minor version adds are ignored. It stores the base text with its SHA-256 hash (`Proposal.BaseHash`), and loading checks the hash and every rule of the proposal: a document that does not match throws `InvalidDataException` with the JSON path of the problem. Custom [invariants](https://co-creative.github.io/netdiff/REVIEW_BRIEF.md#invariants) are stored by name; pass a resolver to `Deserialize` to get them back. Serialization uses a source-generated serializer, so it works with trimming and native AOT.
