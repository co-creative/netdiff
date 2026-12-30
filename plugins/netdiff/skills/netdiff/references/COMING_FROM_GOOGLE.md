<!-- Generated from docs/COMING_FROM_GOOGLE.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Coming from diff-match-patch

Net.Code.DiffMatchPatch started as the C# port of Neil Fraser's [diff-match-patch](https://github.com/google/diff-match-patch). The diff, match and patch algorithms and the delta and patch text formats are the same; the API is not. This page maps the original `diff_match_patch` class onto this library and lists where the results differ.

## The main differences

- **No settings object.** The original keeps its settings in fields of a `diff_match_patch` instance. Here every method is static or an extension method, and the settings are parameters or options records: `DiffOptions`, `PatchOptions`, `MatchSettings` and `PatchSettings`.
- **No time limit by default.** The original stops looking for the shortest diff after 1 second (`Diff_Timeout = 1.0f`). Here `Diff.Compute` and `Patch.Compute` have no time limit unless you set `Timeout`. See [Timeouts and cancellation](DIFFS.md#timeouts-and-cancellation).
- **Immutable results.** `Diff` is a `readonly record struct`; `Patch` is a sealed record; diffs come as a `DiffResult` and patches as a `PatchList`, both immutable. A cleanup returns a new list instead of changing the one you pass.
- **Value equality.** Two diffs, two patches, two diff results or two patch lists with the same contents are equal.
- **Arguments are checked.** A null text, a negative margin or a threshold outside [0, 1] throws an `ArgumentException` at the call.

## Function by function

| diff_match_patch | Net.Code.DiffMatchPatch |
|---|---|
| `diff_main(text1, text2)` | `Diff.Compute(text1, text2)` |
| `diff_main(text1, text2, false)` | `Diff.Compute(text1, text2, new DiffOptions { LineSpeedup = false })` |
| `diff_linesToChars`, `diff_main`, `diff_charsToLines` (line mode) | `Diff.Compute(text1, text2, new DiffOptions { Granularity = DiffGranularity.Line })` |
| Word mode (left as an exercise in the original) | `Diff.Compute(text1, text2, new DiffOptions { Granularity = DiffGranularity.Word })` |
| `diff_cleanupSemantic(diffs)` | `diffs.MakeHumanReadable()`, or `DiffOptions.Cleanup = DiffCleanup.Semantic` |
| `diff_cleanupEfficiency(diffs)` | `diffs.OptimizeForMachineProcessing(diffEditCost)`, or `DiffOptions.Cleanup = DiffCleanup.Efficiency` |
| `diff_text1(diffs)`, `diff_text2(diffs)` | `diffs.Text1()`, `diffs.Text2()` |
| `diff_prettyHtml(diffs)` | `diffs.PrettyHtml()` |
| `diff_toDelta(diffs)` | `diffs.ToDelta()` |
| `diff_fromDelta(text1, delta)` | `DiffList.FromDelta(text1, delta)` |
| `patch_make(text1, text2)` | `Patch.Compute(text1, text2)` |
| `patch_make(diffs)` | `Patch.FromDiffs(diffs)` |
| `patch_make(text1, diffs)` | `Patch.FromDiffs(text1, diffs)` |
| `patch_toText(patches)` | `patches.ToText()` |
| `patch_fromText(text)` | `PatchList.Parse(text)` |
| `patch_apply(patches, text)` | `patches.Apply(text)`, which returns a `PatchApplyResult`; see [below](#patch_apply-results) |
| `patch_deepCopy(patches)` | Not needed: patches are immutable. |
| `match_main(text, pattern, loc)` | `Match.Find(text, pattern, expectedLocation, settings)`, which returns the place and score, or `null`; see [Finding a pattern](FUZZY_PATCHING.md#finding-a-pattern) |
| `new Diff(Operation.INSERT, text)` | `Diff.Insert(text)` or `new Diff(Operation.Insert, text)` |

| Setting | Net.Code.DiffMatchPatch |
|---|---|
| `Diff_Timeout` | `DiffOptions.Timeout`, `PatchOptions.Timeout` (a `TimeSpan?`). |
| `Diff_EditCost` | `DiffOptions.EditCost`, `PatchOptions.EditCost`, and the `diffEditCost` parameter of `OptimizeForMachineProcessing`. |
| `Match_Threshold`, `Match_Distance` | `MatchSettings`, passed to `Apply` and `Match.Find`. |
| `Patch_DeleteThreshold` | `PatchSettings.PatchDeleteThreshold`, passed to `Apply`. |
| `Patch_Margin` | `PatchOptions.Margin`, the `patchMargin` parameter of `Patch.FromDiffs(text1, diffs)`, and `PatchSettings.PatchMargin`, passed to `Apply`. |

## Line and word mode

The original describes line mode as a recipe: encode the lines as characters with `diff_linesToChars`, diff, and decode with `diff_charsToLines`. Here it is `DiffGranularity.Line`, with the same lines (a carriage return is part of its line). Word mode, an exercise in the original, is `DiffGranularity.Word`, with word tokens defined on Unicode categories. Both keep the original's limit of 65,535 distinct tokens. See [Granularity](DIFFS.md#granularity).

The line speed-up (`checklines`) is still `DiffOptions.LineSpeedup`, on by default. It is not line mode: it diffs the lines first and then the changed lines character by character.

## patch_apply results

`patch_apply` returns the new text and a `bool` for each patch after it has split patches longer than 32 characters, so the array can be longer than your list. `Apply` returns a `PatchApplyResult` with one outcome per patch of your list:

| patch_apply | PatchApplyResult |
|---|---|
| `results[0]`, the new text | `result.Text`. The same text. |
| `results[1]`, one `bool` per fragment | `result.Patches.SelectMany(p => p.Fragments).Select(f => f.Status != PatchApplyStatus.Failed)`. The same values, in the same order. |
| All `true` | `result.AllApplied` |

Each outcome also gives the status (`Exact`, `Fuzzy`, `Partial`, `Failed`), the failure reason, where the patch was expected and found, the match score, the edit distance and where its result is in the new text. See [Patching text that has changed](FUZZY_PATCHING.md#the-result).

## Not in the original

Change sets ([`ChangeSet`](CHANGE_SETS.md)), three-way merge ([`Merge.Compute`](MERGE.md)), the render model ([`UnifiedDiff`](RENDERING.md)) and the review API ([`Proposal`](REVIEW.md)) have no counterpart in diff-match-patch.

## Where the results differ

| | Difference | Reason |
|---|---|---|
| V1 | Word and line granularity are options of `Diff.Compute`. The original has line mode only as a recipe and word mode as an exercise. | Diffs that people review need words and lines; defining the tokens makes the results stable. |
| V2 | `Apply` reports one outcome per patch of your list, with its fragments and a `Partial` status, instead of a `bool` per fragment. Statuses and positions ignore the padding `Apply` adds internally, so a patch whose text is found unchanged is `Exact`, even where the original's code takes its path for imperfect matches. The text and which fragments apply are the same. | A program must be able to map results to its own patches, and "exact" must mean that the patch's text was found unchanged. |
| V3 | `ChangeSet`, `Merge`, `UnifiedDiff` and the review API are new. | Reviewing and merging changes needs them. |
| V4 | A cancelled `CancellationToken` throws `OperationCanceledException`. The time limit is `DiffOptions.Timeout`. The original has no cancellation, only `Diff_Timeout`. | A cancelled operation must not look like a valid result. |
| V5 | `DiffList.FromDelta` reads and checks the whole delta when it is called. | The same exceptions, raised at the call. |
| V6 | Arguments are checked: null texts, negative margins and edit costs, thresholds outside [0, 1], a negative `MatchDistance`. | The original fails later, or gives wrong results. |
| V7 | A patch margin of 0 makes patches without context. | The original's `patch_addContext` loops forever with `Patch_Margin = 0`. |
| V8 | `Apply` throws `ArgumentOutOfRangeException` for a `PatchMargin` of 16 or more. | With such a margin, `patch_splitMax` makes no progress and `patch_apply` loops forever, in the original and in 1.0. |
| V9 | With `LineSpeedup = true` (the default), the diff can differ from the C# original's `diff_main` with `checklines`: for 178 of the 1,200 pairs in the test corpus, mostly in how equalities are split, in a few cases in where an edit sits. Both are valid diffs. With `LineSpeedup = false`, the result is the original's. | This is the 1.0 behaviour, kept in 2.0. |
| V10 | [Agent edits](AGENT_EDITS.md#how-an-edit-is-placed) longer than 32 characters are placed fuzzily by matching their first 32 characters with Bitap and then checking the whole against the threshold with an edit distance. The original's `match_main` cannot match patterns longer than 32 characters; its `patch_apply` uses a head-and-tail match for long deletions only. | Agents anchor on whole phrases and sentences, usually longer than 32 characters. |

## Not public

These functions of the original are used inside the library but are not part of its API: `diff_levenshtein`, `diff_xIndex`, `diff_commonPrefix`, `diff_commonSuffix`, `diff_cleanupMerge`, `diff_cleanupSemanticLossless`, `patch_addPadding` and `patch_splitMax`. Fuzzy matching is available through [`Apply`](FUZZY_PATCHING.md), which reports the match score, and through [`Match.Find`](FUZZY_PATCHING.md#finding-a-pattern).
