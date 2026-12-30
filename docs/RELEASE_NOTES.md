# Release notes

## Unreleased

- The agent skill gives the command that runs the `netdiff` tool without installing it, and has the pages it links to, so it can be read without a network. See [The agent skill](AGENT_SKILL.md).

## 2.2.0

Released 2026-12-29.

### New

- **The `netdiff` command.** A .NET tool, `Net.Code.DiffMatchPatch.Tool`, with which a person reviews the changes to a text file: `netdiff review contract.md` opens the stored proposal, and `netdiff review contract.md returned.md` the differences between two versions, in a local page that shows the changes in place or side by side, each with its reason and the decisions on a card beside it. A click on a reason goes through its changes. A Markdown document is shown rendered, with the changes in its sentences, lists and tables; its source is one click away. `netdiff show` reports the review for scripts, and `netdiff apply` writes what was accepted. See [The netdiff command](CLI.md).
- **Ask an agent for a better version** (experimental API). `Proposal.RequestRevision` asks for a revision of a pending change or intent with a comment, `GetRevisionFeedback` and `GetRevisionFeedbackJson` tell the agent, and `Revise` replaces only those changes: every other decision stays. The answer can bring a new reason (`RevisedReason`); the one before stays in `Intent.EarlierReasons`. Requests are stored with the proposal, as `revisionRequests` in the JSON. The page of `netdiff review` has a button for it, shows who proposed each change, and shows the agent's answer as it arrives. See [Revisions](REVIEW.md#revisions).
- **The `netdiff` MCP server.** `netdiff mcp` lets an agent `propose` changes to your text files, `explain` the differences between two files, read the `status` of your review and `revise` what you asked for. It works only in the folders you name, stores nothing without `--allow-write`, and has no tool that accepts or applies. See [The netdiff MCP server](MCP.md).
- **Commands for agents.** `netdiff propose`, `netdiff revise` and `netdiff explain` do the same from a script. See [The netdiff command](CLI.md#propose-revise-and-explain).
- **An agent skill.** `netdiff` teaches a coding agent to use the library. See [The agent skill](AGENT_SKILL.md).

### Changed

- **`Proposal.FromText` gives readable changes** (experimental API). A rewritten phrase was a change for each word, such as `"its"` to `"European"`; now it is one change. Changes on two lines or with different reasons are never joined. The same input can therefore give fewer changes than before; `new HybridOptions { JoinChanges = false }` gives the old ones. See [Agents that return the whole text](AGENT_EDITS.md#agents-that-return-the-whole-text).

- **The playground's Review tab looks like the page of the command.** Each change has its reason and the decisions on a card beside it, and each click on a reason goes to its next change in the text.

### Fixed

- The playground's Review tab dropped the line breaks of a change of several lines when you rewrote it, and did not scroll to a change that only deletes text.

## 2.1.0

Released 2026-12-27.

### New

- **Two agents' answers can be merged.** `Proposal.WithIdPrefix("b-")` puts a prefix before the ids of a proposal's intents, changes and edits and before its choice keys: `first.Merge(second.WithIdPrefix("b-"))`. Without it, two proposals made with `FromEdits` both have a change `c1` and `Merge` refuses them. See [Merge proposals](REVIEW_REBASE.md#merge-proposals).

### Changed

- **The review API keeps whole words** (experimental API). A change made from an agent's edit covers the words that differ, not the characters: `"Buyer"` to `"Customer"` was stored as `"Buy"` to `"Custom"`, so a reviewer could not rewrite it to `"Client"` with `Modify`. The new `AnchorOptions.Granularity` is `Word` by default; `Character` gives the changes of 2.0. The text with every change accepted is the same, but offsets, lengths and `NewText` can differ, and two edits inside one word now overlap. Stored proposals load unchanged.
- **`Merge` refuses two unanchored edits with the same id** (experimental API). It accepted them, and correcting one with `Reanchor` then dropped the other.
- **The playground's Review tab is new.** It opens on an agreement with an agent's changes in place, and shows in five scenarios what the review API does: deciding, correcting the agent, a text that changes during the review, two agents, and a brief. Every review can be undone step by step, shared by link and opened as a C# program. See [Playground](PLAYGROUND.md#review).

### Fixed

- `Merge` could leave an unanchored edit naming a change (`OverlapsChangeId`) that was left out as a duplicate; it now names the change that was kept.
- The playground's Review tab did not show the agent's edits, and the playground did not mark the selected mode, tab and view.

## 2.0.1

Released 2026-12-25.

### Changed

- **The repository moved and was renamed.** `jhgbrt/diff-match-patch` is now [co-creative/netdiff](https://github.com/co-creative/netdiff), one of the co-creative .NET libraries. GitHub redirects the old repository address. The package ID `Net.Code.DiffMatchPatch` and the namespaces do not change.
- **The documentation site moved** to [co-creative.github.io/netdiff](https://co-creative.github.io/netdiff/), the playground with it. The package's project, repository and release-notes links point there.
- **The site links to the other co-creative libraries**: the header leads to all co-creative projects, and the footer lists the libraries under their new names.

### New

- **`llms.txt` and `llms-full.txt`.** The site publishes an index of its pages for language models, and the Markdown of every page next to its HTML page.
- **[For agents](FOR_AGENTS.md).** A page for coding agents and the people who review their code: the call for each task, the rules to follow and the fix for each error.

## 2.0.0

2.0 adds word and line diffs, a structured result for `Apply`, change sets, three-way merge, a render model for diffs and an experimental API for reviewing the changes agents propose, and cleans up the API. It breaks the 1.0 API; the list below gives the migration for each break. The delta and patch text formats are unchanged: `ToDelta`, `FromDelta`, `PatchList.ToText` and `PatchList.Parse` read and write the same text as 1.0 and the original.

### New

- **Diff options and granularity.** `Diff.Compute(text1, text2, DiffOptions?, CancellationToken)`. `DiffOptions.Granularity` is `Character` (the default, the 1.0 result), `Word` or `Line`. Every diff of a word or line diff starts and ends on a token boundary, and the diff texts still concatenate back to the inputs. `DiffOptions.Cleanup` runs a cleanup on the tokens. See [Computing diffs](DIFFS.md#granularity).
- **Structured patch results.** `Apply` returns a `PatchApplyResult`: the text, and one `PatchOutcome` per patch of the list with its status (`Exact`, `Fuzzy`, `Partial`, `Failed`), failure reason, expected and actual position, drift, match score, edit distance, result range and fragments. The text, and which fragments apply, are those of 1.0 and the original. See [Patching text that has changed](FUZZY_PATCHING.md#the-result).
- **Change sets.** `ChangeSet` and `TextEdit`: edits anchored to a base text, in canonical form, with `Apply`, `MapPosition`, `MapRange`, `Compose`, `Invert` and `MapThrough`, and `DiffResult.ToChangeSet()`. See [Change sets](CHANGE_SETS.md).
- **Three-way merge.** `Merge.Compute(baseText, ours, theirs, MergeOptions?, CancellationToken)` returns regions over the base, with conflicts that the caller resolves with `Resolve`. See [Merging texts](MERGE.md).
- **Render model.** `UnifiedDiff.Create(oldText, newText, UnifiedDiffOptions?, CancellationToken)` returns hunks with context lines, line numbers and inline changes, and `ToText()` writes the unified diff text of GNU diff. See [Rendering diffs](RENDERING.md).
- **Patch options.** `Patch.Compute(text1, text2, PatchOptions?, CancellationToken)` with `Timeout`, `EditCost` and `Margin`.
- **Fuzzy search.** `Match.Find(text, pattern, expectedLocation, MatchSettings?)`, the original's `match_main`, returns the place and score of the best match. See [Finding a pattern](FUZZY_PATCHING.md#finding-a-pattern).
- **Review of proposed changes (experimental).** The namespace `Net.Code.DiffMatchPatch.Review`, marked `[Experimental("DMP0001")]`: its API can still change in a 2.x minor version. See [Install](INSTALL.md#the-review-api-is-experimental).
  - `Proposal`: an immutable set of changes over a base text, grouped by intent, with decisions (`Accept`, `Reject`, `Modify`, `Choose`, `Reopen`, per intent, `Split`) whose rules the proposal enforces, choice groups for alternatives, and rendering with the origin of every character (`AttributedText`). See [Reviewing proposed changes](REVIEW.md).
  - Agent edits: `AgentEdit` (find, replace, context, occurrence) anchored exactly, with white space normalised, or fuzzily; edits that do not anchor are kept with candidates, `AnchorReport.ToFeedback()` and `ToFeedbackJson()` tell the agent how to fix them, and `Reanchor` takes the corrections. `Proposal.FromText` reads agents that return the whole text, with their claims. See [Agent edits](AGENT_EDITS.md).
  - `Brief` (scope, protected ranges, preserved patterns, custom `IInvariant`s) and `Proposal.Review()`, a report that lists what needs attention first. See [Briefs and the review report](REVIEW_BRIEF.md).
  - `Proposal.Rebase` onto a changed base, with the editor's change set or a diff, and `Proposal.Merge` of two proposals over one base. See [Rebasing and merging proposals](REVIEW_REBASE.md).
  - JSON: `ProposalJson` stores proposals in the versioned format `"dmp.proposal/1"`; `AgentEditJson.Parse` reads agent output leniently, and `AgentEditJson.Schema` is the JSON Schema for tool definitions. Serialization works with trimming and native AOT.
- **Targets and dependencies.** The package targets `net10.0` as well as `netstandard2.1`; the `net10.0` build is trimmable and AOT-compatible. It depends on System.Text.Json, besides System.Collections.Immutable; on `net10.0` both are part of the framework, so the packages are only referenced for `netstandard2.1`.
- **XML documentation** on every public type and member, in the package.
- **Playground.** The documentation site has a [playground](PLAYGROUND.md) that runs the library in the browser: diff, patch, merge and review your own texts, or run the C# examples of the pages, each of which has a **Try it** link.

### Breaking changes

| # | Change | Migration |
|---|---|---|
| 1 | `ImmutableListWithValueSemantics<T>` is internal. `Patch.Diffs` is an `ImmutableArray<Diff>`; `Patch` still compares its diffs element by element. | Use `Patch.Diffs` as an `ImmutableArray<Diff>`; for an `IEnumerable<Diff>` nothing changes. |
| 2 | `PatchList` is an immutable, sealed class (`IReadOnlyList<Patch>`, value equality) instead of a static class. `ToText`, `Apply` and `Parse` are its members. Every method that returns patches returns a `PatchList`. | Calls such as `patches.ToText()` and `PatchList.Parse(text)` compile as before. Replace `IImmutableList<Patch>` or `ImmutableListWithValueSemantics<Patch>` variables with `PatchList`; make a list with `PatchList.Create(patches)`. |
| 3 | `MakeHumanReadable`, `OptimizeForMachineProcessing` (were `IImmutableList<Diff>`) and `DiffList.FromDelta` (was a lazy `IEnumerable<Diff>`) return a `DiffResult`. `FromDelta` checks the whole delta when it is called. | Use `DiffResult`, or `ToImmutableList()` where an `ImmutableList<Diff>` is needed. Catch `FromDelta`'s `ArgumentException` around the call, not around the enumeration. |
| 4 | `Patch.Compute(string text1, IEnumerable<Diff> diffs, short patchMargin)` is `Patch.FromDiffs(string text1, IEnumerable<Diff> diffs, int patchMargin = 4)`, and builds the list before it returns. In 1.0 it was a lazy iterator that held pooled buffers between items. | Rename the call to `Patch.FromDiffs`. |
| 5 | `Diff.Compute(string, string, float timeoutInSeconds, bool checklines)` and `Diff.Compute(string, string, bool checkLines, bool optimizeForSpeed, CancellationToken)` are replaced by `Diff.Compute(string text1, string text2, DiffOptions? options = null, CancellationToken cancellationToken = default)`. | `Diff.Compute(a, b, 5, false)` becomes `Diff.Compute(a, b, new DiffOptions { Timeout = TimeSpan.FromSeconds(5), LineSpeedup = false })`. |
| 6 | `Patch.Compute(string, string, float diffTimeout, short diffEditCost)` is `Patch.Compute(string text1, string text2, PatchOptions? options = null, CancellationToken cancellationToken = default)`. | Pass `new PatchOptions { Timeout = ..., EditCost = ... }`. |
| 7 | `short` parameters and properties are `int`: `diffEditCost`, `patchMargin`, `PatchSettings.PatchMargin`. | Remove `(short)` casts. |
| 8 | `Apply` returns a `PatchApplyResult` instead of `(string newText, bool[] results)`. It has no `Deconstruct`, so `var (text, applied) = patches.Apply(...)` no longer compiles instead of changing meaning. The flags are per patch of the list; the per-fragment flags of 1.0 are in each outcome's `Fragments`. | Use `result.Text` and `result.AllApplied`, or `result.Patches` for each patch. For the 1.0 array: `result.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed).ToArray()`. |
| 9 | `Patch.Bump`, `Patch.StartsWith`, `Patch.EndsWith`, `Patch.IsEmpty` and `Diff.IsLargeDelete` are internal. `Diff.Empty` is removed. | Use `Diff.Equal("")` for `Diff.Empty`. The others were helpers of the patch algorithm. |
| 10 | `DiffResult`'s public constructors are replaced by `DiffResult.Create(IEnumerable<Diff>)`, which checks its argument. | Replace `new DiffResult(diffs)` with `DiffResult.Create(diffs)`. |
| 11 | Public members check their arguments and throw `ArgumentNullException` or `ArgumentOutOfRangeException` (negative margins and edit costs, thresholds outside [0, 1], a negative `MatchDistance`, a `Timeout` that is not positive). 1.0 threw `NullReferenceException` or gave undefined results. | Pass valid arguments; catch `ArgumentException` where you passed through user input. |
| 12 | A cancelled `CancellationToken` throws `OperationCanceledException`. In 1.0 the token was the time limit: cancelling it returned a valid but longer diff. The `optimizeForSpeed` parameter is gone: as in the original, a time limit enables the half-match speed-up. | Code that used `CancelAfter` as a time limit now gets an exception; set `DiffOptions.Timeout` (or `PatchOptions.Timeout`) instead, and keep the token for cancellation. |
| 13 | `Patch` is a `sealed record`. | Do not derive from `Patch`. |
| 14 | `default(Diff).Text` is `""` instead of `null`. | Remove null checks on `Diff.Text`. |

### Differences from the original diff-match-patch

The original is the reference for the algorithms and the text formats. 2.0 differs from it in these ways:

- **V1. Word and line granularity** are options of `Diff.Compute`. The original has line mode only as a recipe (`diff_linesToChars`) and word mode as an exercise. Reason: diffs that people review need words and lines, and defining the tokens makes the results stable.
- **V2. `Apply` reports per patch of the list**, with its fragments and a `Partial` status; the original returns a `bool` per fragment, after splitting patches longer than 32 characters. Statuses and positions ignore the padding `Apply` adds internally, so a patch whose text is found unchanged is `Exact` even where the original's code takes its path for imperfect matches. The text and which fragments apply are the same. Reason: a program must be able to map results to its own patches, and "exact" must mean that the patch's text was found unchanged.
- **V3. `ChangeSet`, `Merge`, `UnifiedDiff` and the review API** have no counterpart in the original. Reason: reviewing and merging changes needs them.
- **V4. Cancellation throws** `OperationCanceledException`; the time limit is `DiffOptions.Timeout`. The original has no cancellation, only `Diff_Timeout`. Reason: a cancelled operation must not look like a valid result.
- **V5. `FromDelta` checks the whole delta** when it is called. The same exceptions, raised at the call.
- **V6. Arguments are checked** and throw `ArgumentException`s where the original fails later or gives wrong results.
- **V7. A patch margin of 0** makes patches without context. The original's `patch_addContext` loops forever with `Patch_Margin = 0`. Reason: a valid argument must not hang.
- **V8. `PatchMargin` must be less than 16** for `Apply`, which throws `ArgumentOutOfRangeException` otherwise. With a margin of 16 or more (half the 32-bit width of the fuzzy match), `patch_splitMax` makes no progress and loops forever, in the original and in 1.0. Reason: an argument error is better than a hang.
- **V9. The line speed-up gives the 1.0 results, not the original's.** With `LineSpeedup = true` (the default), the diff differs from the C# original's `diff_main` for 178 of the 1,200 pairs in the differential test corpus, mostly in how equalities are split, in a few cases in where an edit sits. Both are valid diffs. This is the 1.0 behaviour, unchanged in 2.0. With `LineSpeedup = false`, the result is the original's.
- **V10. Agent edits longer than 32 characters are placed fuzzily** by matching their first 32 characters with Bitap and then checking the whole against the threshold with an edit distance. The original's `match_main` cannot match patterns longer than 32 characters; its `patch_apply` uses this head-and-tail approach for long deletions only. Reason: agents anchor on whole phrases and sentences, usually longer than 32 characters. This is the one place where the review API extends an algorithm of the original.

### Fixed

- When `Apply` pads the context of a list with one patch, it now pads the end of the patch after its front, as the original's `patch_addPadding` does. 1.0 padded the end from the unpadded diffs, so for a patch that is one short equality the padded patch differed from the original's.

### Performance

[Performance](PERFORMANCE.md) has the 2.0 benchmark results next to the 1.0 baseline. `Apply` on a text that matches the patches exactly takes longer than in 1.0, with the same allocations. A word diff of a large text can take much longer than a character diff with the line speed-up; set a `Timeout` for large texts at `Word` granularity.

## 1.0.0

The first release as the NuGet package Net.Code.DiffMatchPatch. Earlier versions of this code were published only as source, in the namespace `DiffMatchPatch`.

### Changed

- **New name.** The namespace is `Net.Code.DiffMatchPatch`. Replace `using DiffMatchPatch;` with `using Net.Code.DiffMatchPatch;`.
- **`Diff.Compute` returns a `DiffResult`**, an immutable `IReadOnlyList<Diff>`, instead of an `ImmutableList<Diff>`. `MakeHumanReadable` and `OptimizeForMachineProcessing` still return an `IImmutableList<Diff>`.
- **Range-based diff engine.** Diffs are computed and cleaned up as positions in the two texts; strings are created once, for the result. In the benchmarks, diffs and patches allocate 50 to 80 times less memory than before, at the same or a slightly better speed. See [Performance](PERFORMANCE.md).
- **Fewer dependencies.** The package depends on `System.Collections.Immutable` only.

### Fixed

- The semantic cleanup run by `MakeHumanReadable`, and by `Diff.Compute` in line mode, could repeat an equality, so `Text1()` and `Text2()` no longer gave the input texts.
- The semantic cleanup now treats any control whitespace as a line break, as the original does.
- `Patch.Compute` could drop a short equality whose text matched the last diff.
- `Patch.Compute(text1, text2)` without a time limit split the texts on a common substring, which can give a longer diff. It now does that only with a time limit, as `Diff.Compute` and the original do.
- `Patch.Compute(text1, diffs)` now uses its `patchMargin`.
- `Apply` now uses `PatchSettings.PatchMargin`; it always used 4.
- `PatchList.Parse` throws an `ArgumentException` for a line that does not start with a space, `-`, `+` or `@`, as the original does. It read such a line as unchanged text.
