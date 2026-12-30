---
name: netdiff
description: "Use when writing, reviewing or fixing C# code that compares, patches or merges text, or reviews proposed edits, with Net.Code.DiffMatchPatch: Diff.Compute, Patch.Compute, PatchList, Merge.Compute, ChangeSet, UnifiedDiff, Proposal or AgentEdit, or a build with the DMP0001 diagnostic. Gives the call for each task, the rules to follow, and the fix for each error."
---

<!-- Generated from docs/FOR_AGENTS.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# For agents

How to compare, patch, merge and review text with Net.Code.DiffMatchPatch: the call for each task, the rules to follow, and the fix for each error.

This page is for coding agents, and for people who review their code. The tests of the library compile every C# example on it and run them. The other pages of this site give the details; the links lead to them.

## The call for each task

| Task | Call |
|---|---|
| Compare two texts | `Diff.Compute(text1, text2)`: a `DiffResult`, a list of `Diff`s (`Operation` `Equal`, `Delete` or `Insert`, and `Text`). See [Computing diffs](https://co-creative.github.io/netdiff/DIFFS.md). |
| Compare words or lines | `Diff.Compute(text1, text2, new DiffOptions { Granularity = DiffGranularity.Word })`, or `DiffGranularity.Line`. |
| Make a diff a person can read | `.MakeHumanReadable()` on the result, or `DiffOptions.Cleanup = DiffCleanup.Semantic`. See [Cleaning up diffs](https://co-creative.github.io/netdiff/CLEANUP.md). |
| Get the two texts back | `diffs.Text1()`, `diffs.Text2()` |
| Make patches | `Patch.Compute(text1, text2)`: a `PatchList`. From a diff: `Patch.FromDiffs(text1, diffs)`. See [Making and applying patches](https://co-creative.github.io/netdiff/PATCHES.md). |
| Store or send patches | `patches.ToText()`, and `PatchList.Parse(text)` to read them back. |
| Apply patches, also to a text that has changed since | `patches.Apply(text)`: a `PatchApplyResult` with `Text`, `AllApplied` and one outcome per patch in `Patches`. See [Patching text that has changed](https://co-creative.github.io/netdiff/FUZZY_PATCHING.md). |
| Find a pattern near a place | `Match.Find(text, pattern, expectedLocation)`: the place and score, or `null`. |
| Merge two edited versions of a text | `Merge.Compute(baseText, ours, theirs)`; `TryGetText` when there are no conflicts, `Resolve(region => ...)` when there are. See [Merging texts](https://co-creative.github.io/netdiff/MERGE.md). |
| Show a diff in a UI, or as unified diff text | `UnifiedDiff.Create(oldText, newText)`: hunks, lines with numbers, inline changes; `ToText()` writes GNU diff's format. See [Rendering diffs](https://co-creative.github.io/netdiff/RENDERING.md). |
| Anchor edits to a text and map positions through them | `ChangeSet.Create(baseLength, edits)`, or `diffs.ToChangeSet()`; then `MapPosition`, `MapRange`, `Compose`, `Invert`. See [Change sets](https://co-creative.github.io/netdiff/CHANGE_SETS.md). |
| Store a diff compactly | `diffs.ToDelta()`, and `DiffList.FromDelta(text1, delta)`. See [Text formats](https://co-creative.github.io/netdiff/FORMATS.md). |
| Propose edits for a person to review | `Proposal.FromEdits(baseText, intents, edits)` with `AgentEdit`s (find, replace, context), in `Net.Code.DiffMatchPatch.Review`. See [Agent edits](https://co-creative.github.io/netdiff/AGENT_EDITS.md). |
| Read an agent's edits as JSON | `AgentEditJson.Parse(json)`; `AgentEditJson.Schema` is the JSON Schema for a tool definition. |
| Answer a reviewer who asks for a better version | `proposal.GetRevisionFeedback()` says what was asked; `proposal.Revise(targetId, edits, new RevisedReason(description))` replaces those changes and the reason; leave the reason out when it still fits. See [Revisions](https://co-creative.github.io/netdiff/REVIEW.md#revisions). |
| Store a proposal | `ProposalJson.Serialize(proposal)`, `ProposalJson.Deserialize(json)`. See [Reviewing proposed changes](https://co-creative.github.io/netdiff/REVIEW.md#storing-a-proposal). |
| Propose changes to a file without writing code | `netdiff propose <document>` with the intents and edits as JSON on standard input, or the tool `propose` of `netdiff mcp`. For the reasons behind the differences between two files: `explain`. See [The netdiff command](https://co-creative.github.io/netdiff/CLI.md#propose-revise-and-explain) and [the MCP server](https://co-creative.github.io/netdiff/MCP.md). |
| Read and answer the review of a file | `netdiff show <document> --json` (the tool `status`) has the decisions, `revisionRequests` and `unanchoredEdits`; `netdiff revise <document>` (the tool `revise`) answers both. Send `intents` with the reason of each request you answer, rewritten to fit the new text. |
| Let a person review a proposal for a file | Store it with `propose`, or as `<document>.proposal.json` beside the document, and ask the person to run `netdiff review <document>` (the tool `Net.Code.DiffMatchPatch.Tool`). Don't decide or apply for them. See [The netdiff command](https://co-creative.github.io/netdiff/CLI.md). |
| Check or apply that review from a script | `netdiff show <document> --json`, exit code 1 while something is pending or requires attention; `netdiff apply <document>`. |

Everything is in the namespace `Net.Code.DiffMatchPatch`, except the review API in `Net.Code.DiffMatchPatch.Review`. Every result is immutable: a method that changes something returns a new value.

This program does the diff, patch, merge and render tasks:

```csharp
using Net.Code.DiffMatchPatch;

// compare, cleaned up for people
var diffs = Diff.Compute("The cat sat on the mat.", "The dog sat on the log.").MakeHumanReadable();
Console.WriteLine(string.Join(" ", diffs.Where(d => d.Operation != Operation.Equal).Select(d => $"{d.Operation}:{d.Text}")));
// Delete:cat Insert:dog Delete:mat Insert:log

// patch as text, applied to a text that changed since
var patchText = Patch.Compute(
    "The quick brown fox jumps over the lazy dog.",
    "The quick red fox jumps over the lazy dog.").ToText();
var result = PatchList.Parse(patchText).Apply("The quick brown fox jumps over the sleeping cat.");
Console.WriteLine(result.Text); // The quick red fox jumps over the sleeping cat.
Console.WriteLine(result.AllApplied); // True

// merge: a conflict is reported, and you decide it
var merge = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");
Console.WriteLine(merge.HasConflicts); // True
Console.WriteLine(merge.Resolve(region => region.TheirsText).Replace("\n", " ")); // a B2 c

// unified diff text
Console.Write(UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n").ToText());
// @@ -1,3 +1,3 @@
//  a
// -b
// +B
//  c
```

An agent that proposes changes to a text a person reviews writes edits as text to find and replace, never as line numbers or offsets:

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "The Buyer shall pay within 30 days. The Buyer may terminate with 30 days' notice.",
    [new Intent("i1", "Use the defined term Purchaser"), new Intent("i2", "Longer payment term")],
    [
        new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All },
        new AgentEdit("i2", "30 days", "45 days") { Before = "pay within " },
    ]);

Console.WriteLine(proposal.UnanchoredEdits.Length); // 0
Console.WriteLine(proposal.AcceptIntent("i2").Apply());
// The Buyer shall pay within 45 days. The Buyer may terminate with 30 days' notice.
```

## Run the netdiff command

When `netdiff` is not installed, run it from its package. This needs the .NET 10 SDK or later, and installs nothing:

```bash
dotnet dnx Net.Code.DiffMatchPatch.Tool@2.2.0 --yes -- show contract.md --json
```

What follows `--` is what follows `netdiff` in every command on this page.

## Rules

1. **Use the API of this library, not the original's.** There is no `diff_match_patch` class, no `diff_main`, `patch_make` or `patch_apply`, and no settings fields: settings are the options records `DiffOptions`, `PatchOptions`, `MatchSettings` and `PatchSettings`. [Coming from diff-match-patch](https://co-creative.github.io/netdiff/COMING_FROM_GOOGLE.md) maps each function.
2. **Use the 2.0 API, not the 1.0 one.** `Diff.Compute` takes a `DiffOptions`, not a timeout and flags; `Apply` returns a `PatchApplyResult`, not a tuple (`var (text, applied) = ...` does not compile); `Patch.FromDiffs` makes patches from a diff. See the [breaking changes of 2.0](https://co-creative.github.io/netdiff/RELEASE_NOTES.md#breaking-changes).
3. **Check the outcome of `Apply`.** It never throws because a patch did not match: a patch that does not apply leaves its part of the text as it was. Use `AllApplied`, or the `Status` of each outcome in `Patches` (`Exact`, `Fuzzy`, `Partial`, `Failed`), before you treat the text as patched.
4. **Never resolve a merge conflict silently.** `Merge.Compute` reports conflicts and writes no markers. Decide each conflict in `Resolve`, or show it to a person.
5. **Set a time limit with `Timeout`, not with the `CancellationToken`.** There is no time limit by default. `DiffOptions.Timeout` (and `PatchOptions.Timeout`) returns a coarser but correct diff when the time is up; a cancelled token throws `OperationCanceledException` and returns nothing. `Merge.Compute` and `UnifiedDiff.Create` have no time limit, so that their results are deterministic.
6. **Compare words or lines for text that people read.** A character diff of prose splits words. Use `DiffGranularity.Word`, or `MakeHumanReadable()`.
7. **Positions are 0-based UTF-16 offsets**, as `string` indexes are; line numbers in `UnifiedDiff` are 1-based.
8. **Write agent edits that occur once.** Copy `Find` exactly from the base, and add `Before` or `After` context until it is unique, or set `Occurrence`. An edit that cannot be placed with certainty is not guessed: it comes back in `UnanchoredEdits`, and `AnchorReport.ToFeedback()` says how to fix it; send the corrected edit to `Reanchor` with the same id. See [the feedback loop](https://co-creative.github.io/netdiff/AGENT_EDITS.md#the-feedback-loop).
9. **The review API is experimental.** Code that uses `Net.Code.DiffMatchPatch.Review` gets error DMP0001; suppress it knowingly, for the project or the file. Its API can change in a 2.x minor version. See [Install](https://co-creative.github.io/netdiff/INSTALL.md#the-review-api-is-experimental).

## Errors and their fixes

At compile time:

| Error | Cause | Fix |
|---|---|---|
| CS0246: `diff_match_patch` not found | Code written for the original library. | Use `Diff.Compute`, `Patch.Compute` and `patches.Apply`; see [Coming from diff-match-patch](https://co-creative.github.io/netdiff/COMING_FROM_GOOGLE.md). |
| CS1503 or CS1501 on `Diff.Compute` or `Patch.Compute` | 1.0 arguments: a timeout in seconds, `checklines`, an edit cost. | Pass `new DiffOptions { Timeout = TimeSpan.FromSeconds(1), LineSpeedup = false }` or `new PatchOptions { ... }`. |
| CS8129 or CS1061 on `var (text, applied) = patches.Apply(...)` | `Apply` returns a `PatchApplyResult`. | Use `result.Text` and `result.AllApplied`. |
| DMP0001 | The review API is experimental. | `<NoWarn>$(NoWarn);DMP0001</NoWarn>` in the project, or `#pragma warning disable DMP0001`. |

At run time:

| Exception | Cause | Fix |
|---|---|---|
| `ArgumentException` from `PatchList.Parse` | The text is not patch text: a patch without a valid `@@` header, or a line that does not start with a space, `-` or `+`. A unified diff of GNU diff is not patch text. | Parse what `PatchList.ToText` wrote. See [Text formats](https://co-creative.github.io/netdiff/FORMATS.md). |
| `ArgumentException` from `DiffList.FromDelta` | The delta does not fit the text, or is not a delta. | Pass the text the delta was made from. |
| `ArgumentOutOfRangeException` from `Apply` | A threshold outside [0, 1], a negative distance, or a `PatchMargin` that is negative or 16 or more. | Keep the defaults, `MatchSettings.Default` and `PatchSettings.Default`, or valid values. |
| `ArgumentOutOfRangeException` from `Diff.Compute` | A `Timeout` of zero or less. | Leave `Timeout` `null` for no limit. |
| `OperationCanceledException` | The `CancellationToken` was cancelled. There is no partial result. | Use `Timeout` when a coarser result is acceptable. |
| `ArgumentException` from `ChangeSet.Create` or `Apply` | Edits that overlap or fall outside the base, or a text whose length is not `BaseLength`. | Make the edits over the base, in base offsets. |
| `ArgumentException` from `Proposal.FromChanges` | Two changes that overlap, outside a choice group. | Make them alternatives with a choice group, or one change. |
| `InvalidOperationException` from a decision, such as `Accept` | The proposal's rules do not allow it, such as accepting one change of an atomic intent. | Ask first with `CanAccept(id, out var reason)`, and the other `Can...` methods. |
| `InvalidOperationException` from `Revise` | Nobody asked for a revision of that change or intent, or the reason is new while a change of the intent is already decided. | Use a `TargetId` from `RevisionRequests`; correct an edit without a place with `Reanchor`. Leave a decided reason as it is. |
| `netdiff propose` or `explain` says the document already has a proposal | A review is in progress. | Use `revise` to answer it. Don't use `--force` or delete the proposal: that is up to the person. |
| `netdiff revise` says an edit answers nothing | Its `intentId` is not the `target` of an open request, and its `id` is not that of an edit without a place. | Take both from `netdiff show <document> --json`. |
| `netdiff revise` says the answer needs the reason | `intents` lacks the intent that the edits answer. | Send the edits again with `intents`: the `id`, and the `description` and `rationale` that fit the new text. |
| `netdiff apply` ends with exit code 1 | Changes are still pending, or the document changed after the proposal was made. | Ask the person to decide or rebase in `netdiff review`; don't edit the proposal file. |
| `InvalidDataException` from `ProposalJson.Deserialize` | The JSON does not match its base hash or a rule of proposals; the message has the JSON path. | Store what `ProposalJson.Serialize` wrote, unchanged. |
