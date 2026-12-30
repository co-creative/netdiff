<!-- Generated from docs/AGENT_EDITS.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Agent edits

Agents are good at saying what text to replace and bad at counting lines and characters. An `AgentEdit` describes a change the way an agent can write it reliably: the text to find, the replacement, and optionally some text around it to pick the right place. `Proposal.FromEdits` finds the place of each edit in the base (anchors it) and makes it a [proposed change](REVIEW.md). An edit that cannot be placed with certainty is not guessed: it is kept as unanchored, with the reason and the candidate places, and the agent gets feedback to correct it.

## The edit language

| Property | Meaning |
|---|---|
| `IntentId` | The intent the edit serves. |
| `Find` | The text to replace, copied exactly from the base. Not empty. |
| `Replace` | The replacement; empty to delete. |
| `Before`, `After` | Optional text that immediately precedes or follows `Find` in the base, to pick the right place. It is not changed. |
| `Occurrence` | Which place, when `Before + Find + After` occurs more than once: `Occurrence.One` (the default: it must occur exactly once), `Occurrence.All` (every place) or `Occurrence.Nth(n)` (the n-th place, counted from 1). |
| `Id` | Optional; `"e1"`, `"e2"`, ... in input order otherwise. Used to send a corrected edit again. |
| `ChoiceKey` | Edits with the same key become alternatives in a [choice group](REVIEW.md#choice-groups). |

There are no line numbers and no offsets.

```csharp
using Net.Code.DiffMatchPatch.Review;

const string contract = "The Buyer shall pay within 30 days. The Buyer may terminate with 30 days' notice.";

var proposal = Proposal.FromEdits(
    contract,
    [new Intent("i1", "Use the defined term Purchaser"), new Intent("i2", "Longer payment term")],
    [
        new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All },
        new AgentEdit("i2", "30 days", "45 days") { Before = "pay within " },
    ]);

Console.WriteLine(proposal.Changes.Length); // 3
Console.WriteLine(proposal.Preview());
// The Purchaser shall pay within 45 days. The Purchaser may terminate with 30 days' notice.
```

`Occurrence.All` makes one change for each place, so the reviewer can still see each of them. A change only covers the words of `Find` that differ from `Replace`: replacing `"30 days"` with `"45 days"` changes `"30"`. It keeps whole words, so that a reviewer can rewrite one with `Modify`; set `AnchorOptions.Granularity` to `Character` for the smallest change, or to `Line` for whole lines.

## How an edit is placed

Each edit is looked for with three methods, in order; a method is tried only when the previous one found nothing, so an exact place is never passed over for a less certain one:

| Method | Finds | Default |
|---|---|---|
| `Exact` | `Before + Find + After` exactly as written. | Always. |
| `WhitespaceNormalized` | The same text with every run of white space treated as one space: re-wrapped lines and changed indentation still match. | On (`AnchorOptions.AllowWhitespaceNormalization`). |
| `Fuzzy` | The closest text, with the [Bitap match](FUZZY_PATCHING.md) of the original diff-match-patch, anywhere in the base. A place is accepted when its share of errors is at most `AnchorOptions.MatchThreshold` (0.5). | Off (`AnchorOptions.AllowFuzzy`). |

The method and score are recorded on the change in `ProposedChange.Origin`, together with the edit and the place it matched. A whitespace-normalised or fuzzy change is listed in the [review report](https://co-creative.github.io/netdiff/REVIEW_BRIEF.md#the-review-report) so the reviewer checks it.

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "The Buyer shall pay\nwithin 30 days.",
    [new Intent("i1", "Longer payment term")],
    [new AgentEdit("i1", "pay within 30 days", "pay within 45 days")]);

var change = proposal.Changes[0];
Console.WriteLine(change.Origin!.Method); // WhitespaceNormalized
Console.WriteLine(proposal.Preview().Replace("\n", " ")); // The Buyer shall pay within 45 days.
```

Fuzzy matching is off by default because it can place an edit where the agent did not mean it. Turn it on with `new AnchorOptions { AllowFuzzy = true }` for agents that paraphrase, and lower `MatchThreshold` so that only close matches count. A pattern longer than 32 characters is matched on its first 32 characters and then checked as a whole against the threshold; the original diff-match-patch cannot match patterns that long.

## Edits that are not placed

An edit that cannot be placed with certainty becomes an `UnanchoredEdit` in `Proposal.UnanchoredEdits`, with a `Reason` and up to `AnchorOptions.MaxCandidates` (5) `Candidates`, each with its offset, line, column and, for fuzzy places, its score:

| Reason | Meaning |
|---|---|
| `NotFound` | The text is not in the base. |
| `Ambiguous` | It occurs more than once and `Occurrence` is `One`. |
| `OccurrenceOutOfRange` | `Occurrence.Nth(n)` with fewer than n places. |
| `Overlaps` | Its place overlaps the change of an earlier edit (`OverlapsChangeId`) that is not an alternative to it. |
| `UnknownIntent` | It names an intent the proposal does not have. |

The other edits are placed as usual; nothing an agent proposed is lost.

## The feedback loop

`Proposal.AnchorReport` lists the unanchored edits and the changes placed by a method other than `Exact`. `AnchorReport.ToFeedback()` writes the unanchored edits as text for the agent: for each, what went wrong, where the candidates are with a quote of the base, and what would fix it. `Proposal.Reanchor` takes the corrected edits, with the same ids, and places them by the same rules:

```csharp
using Net.Code.DiffMatchPatch.Review;

const string contract = "The Buyer shall pay within 30 days. The Buyer may terminate with 30 days' notice.";
var intents = new[] { new Intent("i1", "Longer payment term") };

var proposal = Proposal.FromEdits(contract, intents, [new AgentEdit("i1", "30 days", "45 days")]);

Console.WriteLine(proposal.UnanchoredEdits[0].Reason); // Ambiguous
Console.Write(proposal.AnchorReport.ToFeedback());
// 1 edit was not applied. Correct the edits below and send them again with the same ids.
//
// Edit e1: ambiguous, 2 matches:
//   line 1, column 28: "30 days. The Buyer may terminate with 30..."
//   line 1, column 66: "30 days' notice."
//   To fix: add "before" or "after" context that occurs only at the intended place, or set "occurrence" to the number of the place, or to "all".

// The agent's answer to the feedback:
var corrected = proposal.Reanchor([new AgentEdit("i1", "30 days", "45 days") { Id = "e1", Before = "pay within " }]);

Console.WriteLine(corrected.UnanchoredEdits.Length); // 0
Console.WriteLine(corrected.Preview()); // The Buyer shall pay within 45 days. The Buyer may terminate with 30 days' notice.
```

`ToFeedback()` returns an empty string when every edit was placed. `ToFeedbackJson()` gives the same feedback as JSON, for agents that take structured input:

```json
{"unanchoredEdits":[{"id":"e1","intentId":"i1","reason":"ambiguous",
  "candidates":[{"line":1,"column":28,"start":27,"length":7,"quote":"30 days. The Buyer may terminate with 30","score":0}, ...],
  "fix":"add \"before\" or \"after\" context ..."}]}
```

### When the reviewer asks for something else

The feedback above is about edits without a place. A reviewer can also ask for a better version of a change that has one: `Proposal.GetRevisionFeedback()` tells the agent what was asked, and `Proposal.Revise` takes its answer. See [Revisions](REVIEW.md#revisions). [The netdiff command](CLI.md#propose-revise-and-explain) and [the MCP server](MCP.md) take both kinds of answer in one call, `revise`.

## Intent regions

An intent can say where it may change the text: `Intent.Within` is a list of `RegionAnchor`s, found like edits (`Find`, `Before`, `After`, `Occurrence`). A change of the intent outside its regions is listed in the review report as `OutsideIntentRegion`: an agent asked to fix clause 2.3 that also touched clause 7 should be noticed.

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "2.3 Payment within 30 days.\n7.1 Notice of 30 days.\n",
    [new Intent("i1", "Longer payment term") { Within = [new RegionAnchor("2.3 Payment within 30 days.")] }],
    [new AgentEdit("i1", "30 days", "45 days") { Occurrence = Occurrence.All }]);

Console.WriteLine(proposal.GetIntentRegions("i1")[0]); // TextRange { Start = 0, Length = 27, End = 27 }
foreach (var item in proposal.Review().Items)
{
    Console.WriteLine($"{item.Kind}: {string.Join(", ", item.ChangeIds)}");
}
// OutsideIntentRegion: c2
// Pending: c1
```

A region that cannot be placed is listed in `Proposal.UnanchoredRegions` and in the report.

## Agents that return the whole text

Some agents answer with the complete new text. A plain diff of it loses the agent's reasons, so `Proposal.FromText` takes the new text and the agent's claims: the edits it says it made, with their intents. It diffs the base and the new text (by word, by default) and assigns each difference to a claim that covers it. What the diff shows and no claim explains is listed in `Proposal.Unclaimed`; a claim that the new text does not carry out is in `Proposal.UnrealisedClaims`. Both are in the review report.

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromText(
    "The Buyer shall pay within 30 days.",
    "The Purchaser shall pay within 60 days.",
    [new Intent("i1", "Use the defined term Purchaser")],
    [new AgentEdit("i1", "Buyer", "Purchaser")]);

foreach (var change in proposal.Changes)
{
    Console.WriteLine($"{change.Id} '{change.NewText}' for {change.IntentId ?? "no intent"}");
}
// c1 'Purchaser' for i1
// c2 '60' for no intent
Console.WriteLine(proposal.Unclaimed[0].Id); // c2
```

The smallest diff keeps every word the two texts share by chance, so a rewritten phrase would become a change for each word. `FromText` therefore joins neighbouring changes when the text between them is short: at most as many words, spaces and punctuation marks as the longer side of each of them. It never joins changes on two lines, or changes with different reasons:

```csharp
using Net.Code.DiffMatchPatch.Review;

const string before = "Data is stored in any country in which the Supplier operates. Notice is 30 days.";
const string after = "Data is stored only in the European Economic Area. Notice is 60 days.";

foreach (var change in Proposal.FromText(before, after, [], []).Changes)
{
    Console.WriteLine($"{before.Substring(change.Start, change.Length)} -> {change.NewText}");
}
// in any country in which the Supplier operates -> only in the European Economic Area
// 30 -> 60
```

`HybridOptions` sets the `Granularity` and `Cleanup` of the diff and the `Anchoring` of the claims. With `JoinChanges = false`, every difference of the word diff is a change of its own.

## Reading agent output

`AgentEditJson.Parse` reads what an agent writes, `{ "intents": [...], "edits": [...] }` or a bare array of edits, with camelCase property names (`intentId`, `find`, `replace`, `before`, `after`, `occurrence`, `id`, `choiceKey`; for intents `id`, `description`, `rationale`, `cohesion`, `requires`, `producer`, `within`). `occurrence` is `"one"`, `"all"` or a positive integer.

Parsing never throws for a mistake of the agent. An intent or edit that is not valid is skipped, and `Errors` says where it is and what is wrong, so one bad edit does not lose the others. Text that is not JSON gives one error.

```csharp
using Net.Code.DiffMatchPatch.Review;

var result = AgentEditJson.Parse("""
    { "intents": [ { "id": "i1", "description": "Longer payment term" } ],
      "edits": [ { "intentId": "i1", "find": "30 days", "replace": "45 days", "before": "within " },
                 { "intentId": "i1", "replace": "60 days" } ] }
    """);

Console.WriteLine(result.Edits.Length); // 1
Console.WriteLine(result.Errors[0]); // $.edits[1]: "find" is missing; it must be the non-empty text to replace.

var proposal = Proposal.FromEdits("The Buyer shall pay within 30 days.", result.Intents, result.Edits);
Console.WriteLine(proposal.Preview()); // The Buyer shall pay within 45 days.
```

Send the errors back to the agent with the anchoring feedback.

## A tool definition for agents

`AgentEditJson.Schema` is the JSON Schema (draft 2020-12) of the document `Parse` reads, with a description on every property. Use it as the input schema of a tool that the agent calls to propose edits; every document valid under it parses without errors.

```csharp fragment
var tool = new
{
    name = "propose_edits",
    description = "Propose changes to the document for review. Group them by intent.",
    input_schema = JsonDocument.Parse(AgentEditJson.Schema).RootElement,
};
```
