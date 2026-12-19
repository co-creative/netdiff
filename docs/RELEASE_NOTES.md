# Release notes

## 2.0.0

2.0 adds word and line diffs, a structured result for `Apply`, change sets, three-way merge and a render model for diffs, and cleans up the API. It breaks the 1.0 API; the list below gives the migration for each break. The delta and patch text formats are unchanged: `ToDelta`, `FromDelta`, `PatchList.ToText` and `PatchList.Parse` read and write the same text as 1.0 and the original.

### New

- **Diff options and granularity.** `Diff.Compute(text1, text2, DiffOptions?, CancellationToken)`. `DiffOptions.Granularity` is `Character` (the default, the 1.0 result), `Word` or `Line`. Every diff of a word or line diff starts and ends on a token boundary, and the diff texts still concatenate back to the inputs. `DiffOptions.Cleanup` runs a cleanup on the tokens. See [Computing diffs](DIFFS.md#granularity).
- **Structured patch results.** `Apply` returns a `PatchApplyResult`: the text, and one `PatchOutcome` per patch of the list with its status (`Exact`, `Fuzzy`, `Partial`, `Failed`), failure reason, expected and actual position, drift, match score, edit distance, result range and fragments. The text, and which fragments apply, are those of 1.0 and the original. See [Patching text that has changed](FUZZY_PATCHING.md#the-result).
- **Change sets.** `ChangeSet` and `TextEdit`: edits anchored to a base text, in canonical form, with `Apply`, `MapPosition`, `MapRange`, `Compose`, `Invert` and `MapThrough`, and `DiffResult.ToChangeSet()`. See [Change sets](CHANGE_SETS.md).
- **Three-way merge.** `Merge.Compute(baseText, ours, theirs, MergeOptions?, CancellationToken)` returns regions over the base, with conflicts that the caller resolves with `Resolve`. See [Merging texts](MERGE.md).
- **Render model.** `UnifiedDiff.Create(oldText, newText, UnifiedDiffOptions?, CancellationToken)` returns hunks with context lines, line numbers and inline changes, and `ToText()` writes the unified diff text of GNU diff. See [Rendering diffs](RENDERING.md).
- **Patch options.** `Patch.Compute(text1, text2, PatchOptions?, CancellationToken)` with `Timeout`, `EditCost` and `Margin`.
- **XML documentation** on every public type and member, in the package.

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
- **V3. `ChangeSet`, `Merge` and `UnifiedDiff`** have no counterpart in the original. Reason: reviewing and merging changes needs them.
- **V4. Cancellation throws** `OperationCanceledException`; the time limit is `DiffOptions.Timeout`. The original has no cancellation, only `Diff_Timeout`. Reason: a cancelled operation must not look like a valid result.
- **V5. `FromDelta` checks the whole delta** when it is called. The same exceptions, raised at the call.
- **V6. Arguments are checked** and throw `ArgumentException`s where the original fails later or gives wrong results.
- **V7. A patch margin of 0** makes patches without context. The original's `patch_addContext` loops forever with `Patch_Margin = 0`. Reason: a valid argument must not hang.
- **V8. `PatchMargin` must be less than 16** for `Apply`, which throws `ArgumentOutOfRangeException` otherwise. With a margin of 16 or more (half the 32-bit width of the fuzzy match), `patch_splitMax` makes no progress and loops forever, in the original and in 1.0. Reason: an argument error is better than a hang.
- **V9. The line speed-up gives the 1.0 results, not the original's.** With `LineSpeedup = true` (the default), the diff differs from the C# original's `diff_main` for 178 of the 1,200 pairs in the differential test corpus, mostly in how equalities are split, in a few cases in where an edit sits. Both are valid diffs. This is the 1.0 behaviour, unchanged in 2.0. With `LineSpeedup = false`, the result is the original's.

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
