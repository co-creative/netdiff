# Coming from diff-match-patch

Net.Code.DiffMatchPatch started as the C# port of Neil Fraser's [diff-match-patch](https://github.com/google/diff-match-patch). The algorithms and the text formats are the same; the API is not. This page maps the original `diff_match_patch` class onto this library.

## The main differences

- **No settings object.** The original keeps its settings in fields of a `diff_match_patch` instance. Here every method is static or an extension method, and the settings are parameters, `MatchSettings` or `PatchSettings`.
- **No time limit by default.** The original stops looking for the shortest diff after 1 second (`Diff_Timeout = 1.0f`). Here `Diff.Compute` and `Patch.Compute` have no time limit unless you pass one. See [Timeouts and cancellation](DIFFS.md#timeouts-and-cancellation).
- **Immutable results.** `Diff` is a `readonly record struct`; `Patch` is a record; methods return immutable lists. A cleanup returns a new list instead of changing the one you pass.
- **Value equality.** Two diffs, two patches or two lists of patches with the same contents are equal.

## Function by function

| diff_match_patch | Net.Code.DiffMatchPatch |
|---|---|
| `diff_main(text1, text2)` | `Diff.Compute(text1, text2)` |
| `diff_main(text1, text2, checklines)` | `Diff.Compute(text1, text2, checklines: false)` |
| `diff_cleanupSemantic(diffs)` | `diffs.MakeHumanReadable()` |
| `diff_cleanupEfficiency(diffs)` | `diffs.OptimizeForMachineProcessing(diffEditCost)` |
| `diff_text1(diffs)`, `diff_text2(diffs)` | `diffs.Text1()`, `diffs.Text2()` |
| `diff_prettyHtml(diffs)` | `diffs.PrettyHtml()` |
| `diff_toDelta(diffs)` | `diffs.ToDelta()` |
| `diff_fromDelta(text1, delta)` | `DiffList.FromDelta(text1, delta)` |
| `patch_make(text1, text2)` | `Patch.Compute(text1, text2)` |
| `patch_make(diffs)` | `Patch.FromDiffs(diffs)` |
| `patch_make(text1, diffs)` | `Patch.Compute(text1, diffs)` |
| `patch_toText(patches)` | `patches.ToText()` |
| `patch_fromText(text)` | `PatchList.Parse(text)` |
| `patch_apply(patches, text)` | `patches.Apply(text)`, which returns `(newText, results)` |
| `patch_deepCopy(patches)` | Not needed: patches are immutable. |
| `new Diff(Operation.INSERT, text)` | `Diff.Insert(text)` or `new Diff(Operation.Insert, text)` |

| Setting | Net.Code.DiffMatchPatch |
|---|---|
| `Diff_Timeout` | The `timeoutInSeconds` parameter of `Diff.Compute`, `diffTimeout` of `Patch.Compute`. |
| `Diff_EditCost` | The `diffEditCost` parameter of `OptimizeForMachineProcessing` and `Patch.Compute`. |
| `Match_Threshold`, `Match_Distance` | `MatchSettings`, passed to `Apply`. |
| `Patch_DeleteThreshold` | `PatchSettings.PatchDeleteThreshold`, passed to `Apply`. |
| `Patch_Margin` | The `patchMargin` parameter of `Patch.Compute(text1, diffs)`, and `PatchSettings.PatchMargin`, passed to `Apply`. |

## Not public

These functions of the original are used inside the library but are not part of its API: `match_main`, `diff_levenshtein`, `diff_xIndex`, `diff_commonPrefix`, `diff_commonSuffix`, `diff_cleanupMerge`, `diff_cleanupSemanticLossless`, `patch_addPadding` and `patch_splitMax`. Fuzzy matching is available through [`Apply`](FUZZY_PATCHING.md).
