## Why

Net.Code.DiffMatchPatch 1.0 is a faithful port of diff-match-patch: it diffs characters, applies patches fuzzily and reports success as one `bool` per internal patch fragment. The target use case for 2.0 is different: a .NET application in which agents propose changes to text (documents, contracts, configuration, templates) and people review, accept or reject them, as with track changes. That needs diffs at the granularity people read (words, lines), patch application that says what happened and where, a three-way merge that reports conflicts instead of guessing, and a model a UI can render without parsing HTML. The 1.0 API also exposes implementation helpers and returns diffs and patches as four different collection types. We fix both in one major version, 2.0.0, because a public API break needs a major version (AGENTS.md).

## What Changes

- **Diff granularity.** `Diff.Compute` takes a `DiffOptions` with a `DiffGranularity` of `Character` (default, the 1.0 behaviour), `Word` or `Line`. Every diff boundary in a word or line diff falls on a token boundary, and the diff texts still concatenate back to the inputs.
- **Structured patch application. BREAKING.** `Apply` returns a `PatchApplyResult` instead of `(string newText, bool[] results)`. It holds the resulting text and one outcome per input patch: status (applied exactly, applied fuzzily, partially applied, failed), failure reason, expected and actual location, drift, match score and edit distance, and where the patch's result sits in the output text. The matching and the resulting text are unchanged from 1.0 and the original.
- **Three-way merge.** New `Merge.Compute(base, ours, theirs, MergeOptions)` returns a `MergeResult`: an ordered list of regions over the base text (unchanged, changed by ours, changed by theirs, changed identically by both, conflict). It never picks a side for a conflict; the caller resolves conflicts explicitly.
- **Diff render model.** New `UnifiedDiff.Create(text1, text2, UnifiedDiffOptions)` returns hunks with context lines, 1-based old and new line numbers, and inline word-level change ranges per line. `UnifiedDiff.ToText()` writes the standard unified diff format, which agents and tools read.
- **Change sets.** New `ChangeSet`: a canonical, immutable list of `TextEdit`s (start and length in a base text, replacement text) with `Apply`, `MapPosition`, `MapRange`, `Compose`, `Invert` and `MapThrough`, and `DiffResult.ToChangeSet()`. Mapping positions and ranges through a change set is the primitive that three-way merge, the review Proposal's rebase, scope checks and provenance are all built on, as in the change models of CodeMirror 6 and ProseMirror.
- **API clean-up. BREAKING.** The 2.0 breaks, in full:
  1. `ImmutableListWithValueSemantics<T>` becomes internal. `Patch.Diffs` becomes `ImmutableArray<Diff>`; `Patch` keeps value equality by comparing its diffs element by element.
  2. `PatchList` changes from a static class to an immutable, sealed `PatchList : IReadOnlyList<Patch>, IEquatable<PatchList>` with value equality. `ToText`, `Apply` and `Parse` become its members. Every method that returns patches returns a `PatchList`.
  3. Every method that returns diffs returns a `DiffResult`: `MakeHumanReadable`, `OptimizeForMachineProcessing` (were `IImmutableList<Diff>`) and `DiffList.FromDelta` (was a lazy `IEnumerable<Diff>`). `FromDelta` now validates the whole delta when called, not when enumerated.
  4. `Patch.Compute(string text1, IEnumerable<Diff> diffs, short patchMargin)` is renamed `Patch.FromDiffs(string text1, IEnumerable<Diff> diffs, int patchMargin = 4)` and returns a `PatchList` built eagerly. In 1.0 it was a lazy iterator that held pooled buffers across `yield`.
  5. `Diff.Compute(string, string, float timeoutInSeconds, bool checklines)` and `Diff.Compute(string, string, bool checkLines, bool optimizeForSpeed, CancellationToken)` are replaced by `Diff.Compute(string text1, string text2, DiffOptions? options = null, CancellationToken cancellationToken = default)`. The timeout becomes `DiffOptions.Timeout` (`TimeSpan?`), `checklines` becomes `DiffOptions.LineSpeedup`.
  6. `Patch.Compute(string, string, float diffTimeout, short diffEditCost)` becomes `Patch.Compute(string text1, string text2, PatchOptions? options = null, CancellationToken cancellationToken = default)`.
  7. `short` parameters and properties become `int`: `diffEditCost`, `patchMargin`, `PatchSettings.PatchMargin`.
  8. `Apply` returns `PatchApplyResult` (see above).
  9. `Patch.Bump`, `Patch.StartsWith`, `Patch.EndsWith`, `Patch.IsEmpty` and `Diff.IsLargeDelete` become internal. `Diff.Empty` is removed (it was `Equal("")`).
  10. `DiffResult`'s public constructors are replaced by `DiffResult.Create(IEnumerable<Diff>)`, which validates its argument.
  11. Public members validate their arguments (`ArgumentNullException`, `ArgumentOutOfRangeException` for negative margins, thresholds outside [0, 1], and so on). 1.0 threw `NullReferenceException` or produced undefined results.
  12. **Behaviour:** a cancelled `CancellationToken` throws `OperationCanceledException`. In 1.0 the token was the time limit: cancelling it returned a valid but non-minimal diff. The time limit is now `DiffOptions.Timeout`. The `optimizeForSpeed` parameter goes: as in the original, setting a timeout enables the half-match speed-up.
  13. `Patch` becomes a `sealed record` (it was an unsealed `public record`), so it cannot be derived from.
  14. `default(Diff).Text` returns `""` instead of `null`.
- `PrettyHtml` stays, unchanged, as the original's `diff_prettyHtml`. The render model is the supported way to present diffs.
- The package version becomes 2.0.0.

### Follow-up this change must enable

A separate, later change adds a **Proposal** review type: a base text plus a set of changes with stable ids, accepted or rejected one by one, rebased when the base moves, and checked against a declared scope. This change does not specify it. It provides what that type needs: `ChangeSet` with position and range mapping for rebase, scope ranges and provenance; `MapThrough` with an outcome per edit (mapped, already applied, conflict) for per-change rebase; and three-way merge on the same conflict rule. That change is `review-proposal-model`.

## Capabilities

### New Capabilities

- `diff-granularity`: diffs at character, word and line granularity, with defined word and line tokens, token-boundary guarantees and the token-count limit.
- `structured-patch-apply`: patch application that reports, per input patch, status, location, drift, match score, edit distance and result range, with the 1.0 matching unchanged.
- `three-way-merge`: merge of two texts derived from a common base into regions with explicit conflicts, with defined rules for overlapping, adjacent, identical and same-point changes, built on `ChangeSet.MapThrough`.
- `change-set`: canonical edit lists over a base, with apply, position and range mapping (with insertion association), composition, inversion and per-edit mapping through another change set.
- `diff-render-model`: a UI-neutral model of a line diff (hunks, context, line numbers, inline changes) and its unified diff text.

### Modified Capabilities

None. `openspec/specs/` is empty; the 1.0 surface is not specified there, so the breaks above are listed here rather than as modified requirements.

## Impact

- **Public API:** breaking; version 2.0.0. See the numbered list above. A migration table goes in `docs/COMING_FROM_GOOGLE.md` and `docs/RELEASE_NOTES.md`.
- **Delta and patch text formats:** unchanged. `ToDelta`, `FromDelta`, `PatchList.ToText` and `PatchList.Parse` read and write the same text as 1.0 and the original. The unified diff text from `UnifiedDiff.ToText()` is a separate, new output (GNU unified format, line-based, not URL-encoded); it is not read by `PatchList.Parse`.
- **Divergences from the original diff-match-patch** (recorded in design.md and in the release notes):
  - Word and line granularity as public options. The original documents line mode only as a recipe (`diff_linesToChars`) and word mode as an exercise; we make them first-class with defined tokens.
  - `Apply` reports per input patch, not per fragment after splitting patches longer than 32 characters, and adds a partially-applied status. Status, location and edit distance ignore the padding `Apply` adds internally, so a patch whose own text matches verbatim is reported as exact even where the original takes its imperfect-match path. The resulting text is identical to the original's.
  - Three-way merge, base-anchored edits and the render model have no counterpart in the original.
  - Cancellation throws `OperationCanceledException`; the original has no cancellation, only `Diff_Timeout`, which `DiffOptions.Timeout` keeps.
  - `FromDelta` validates eagerly (same exceptions, raised earlier).
  - Argument validation throws where the original would fail later or not at all.
- **Dependencies and target:** stays on `netstandard2.1` with `System.Collections.Immutable` only. Word tokens use `CharUnicodeInfo`, which netstandard2.1 has; full Unicode word segmentation (UAX #29) is not used because it would need data tables or a dependency.
- **Docs and site:** `DIFFS.md`, `PATCHES.md`, `FUZZY_PATCHING.md`, `FORMATS.md`, `QUICKSTART.md`, `COMING_FROM_GOOGLE.md`, `RELEASE_NOTES.md`, `PERFORMANCE.md` and `index.md` change; new pages `CHANGE_SETS.md`, `MERGE.md` and `RENDERING.md` are added to `docs/site.json`. Every C# sample is compiled by `DocumentationSnippetTests`.
- **Benchmarks:** word and line diffs, merge, the render model and the new `Apply` get BenchmarkDotNet benchmarks. No speed or allocation claim is made until the results are in `docs/PERFORMANCE.md`.

## Non-goals

- The Proposal review type (ids, accept/reject, rebase, scope checks): a separate change.
- Structured documents (JSON, XML, Markdown trees, Word files): this library diffs plain text.
- Full UAX #29 word segmentation and dictionary-based segmentation for scripts written without spaces (Thai, Lao, Khmer, Burmese).
- Side-by-side rows, HTML or any UI rendering beyond the model and the unified diff text.
- Reading unified diffs back in, or applying them.
- Move detection in diffs and the render model, and showing formatting changes apart from content changes: deferred to later changes (listed under "Deferred" in `review-proposal-model`).
- A public fuzzy-match API (`match_main`). The match score is reported through `Apply`; the public `Match` API is added by `review-proposal-model`, which needs it for anchoring edits.
- Changing the diff, match or patch algorithms, or the patch and delta text formats.
