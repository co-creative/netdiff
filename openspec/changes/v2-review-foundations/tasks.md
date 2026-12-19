## 1. Baseline

- [x] 1.1 Add BenchmarkDotNet benchmarks for the 1.0 `Diff.Compute` (character, with and without `checklines`), `Patch.Compute` and `Apply` (exact, fuzzy and failing targets) on `Speedtest1.txt`/`Speedtest2.txt`, run them on 1.0.0 and keep the results as the baseline for tasks 9.x
- [x] 1.2 Set `<Version>` in `Net.Code.DiffMatchPatch.csproj` to `2.0.0` (no test; checked by the pack step of `release.yml`)

## 2. API clean-up (tests first)

- [x] 2.1 Write failing tests `PatchListTests.ValueEquality`, `PatchListTests.EmptyAndCreate`, `PatchTests.DiffsAreImmutableArrayWithValueEquality`; then turn `PatchList` into a sealed immutable `IReadOnlyList<Patch>, IEquatable<PatchList>` with `Empty`, `Create`, `ToText`, `Parse`, and `Patch.Diffs` into `ImmutableArray<Diff>` with element-wise equality
- [x] 2.2 Make `ImmutableListWithValueSemantics<T>` internal, or delete it if nothing uses it after 2.1; update `PatchTests` and `OriginalTests` to the new types
- [x] 2.3 Write failing tests `DiffResultTests.ValueEquality`, `DiffResultTests.CreateValidates`, `DiffListTests.CleanupsReturnDiffResult`; then make `MakeHumanReadable` and `OptimizeForMachineProcessing` return `DiffResult`, replace the `DiffResult` constructors with `DiffResult.Create`, and add value equality
- [x] 2.4 Write failing test `DiffList_FromDeltaTests.InvalidDeltaThrowsAtCall` (no enumeration); then make `FromDelta` eager and return `DiffResult`
- [x] 2.5 Write failing tests `PatchTests.FromDiffsWithText1ReturnsPatchList` and `PatchTests.FromDiffsWithText1UsesMargin`; then rename `Patch.Compute(text1, diffs, short)` to `Patch.FromDiffs(text1, diffs, int patchMargin = 4)`, build it eagerly and return its pooled buffers before returning
- [x] 2.6 Change `short` to `int` for `diffEditCost`, `patchMargin` and `PatchSettings.PatchMargin`; update callers and tests
- [x] 2.7 Make `Patch.Bump`, `StartsWith`, `EndsWith`, `IsEmpty` and `Diff.IsLargeDelete` internal, remove `Diff.Empty`; write test `DiffTests.DefaultDiffHasEmptyText` and make `Diff.Text` return `""` for `default(Diff)`
- [x] 2.8 Write argument-validation tests (`*_ValidationTests`: null texts, null diffs, negative margins and edit costs, thresholds outside [0, 1], negative `MatchDistance`); then add the checks to every public member
- [x] 2.9 Add or complete XML docs on every public type and member (fix the `MatchTreshold`/`PatchDeleteTreshold` parameter names in the docs); enable `GenerateDocumentationFile` and treat missing-doc warnings (CS1591) as errors for the library

## 3. Diff options, time limit and cancellation

- [x] 3.1 Write failing tests `Diff_ComputeTests.DefaultOptionsMatchOriginal` (differential, character granularity, both `LineSpeedup` values), `Diff_ComputeTests.ZeroOrNegativeTimeoutThrows`, `Diff_ComputeTests.CancelledTokenThrows`, `Diff_ComputeTests.TimeoutGivesValidDiff`
- [x] 3.2 Add `DiffOptions`, `DiffGranularity`, `DiffCleanup`; replace both `Diff.Compute` overloads with `Diff.Compute(text1, text2, DiffOptions?, CancellationToken)`; in `DiffEngine`, turn the timeout into a deadline and throw on cancellation (divergence V4)
- [x] 3.3 Add `PatchOptions` and `Patch.Compute(text1, text2, PatchOptions?, CancellationToken)`; tests `PatchTests.ComputeWithOptionsMatchesOriginal`, `PatchTests.ComputeCancelledThrows`

## 4. Diff granularity

- [x] 4.1 Write failing tests `TokenizerTests.Lines` (spec scenarios "Last line without a line feed", "A changed line ending is a changed line") and `TokenizerTests.Words` (punctuation, combining marks, ideographs, line breaks, white-space runs, surrogate pairs, lone surrogates, Hangul)
- [x] 4.2 Implement the internal line and word tokenizers on ranges (design D3), with the ideographic ranges from the spec; turns `TokenizerTests` (4.1) green
- [x] 4.3 Generalize `LineToCharCompressor` into `TokenCompressor` (ranges, `OrdinalHash`, the 43,690/65,535 cap and remainder rule); keep `TextUtil_LinesToCharsTests` and `TokenizerTests` green
- [x] 4.4 Write failing tests `Diff_GranularityTests` for every diff-granularity scenario (word and line results, round trips with `\r\n` and surrogate pairs, token-boundary property over a corpus, `LineSpeedup` ignored for `Line`)
- [x] 4.5 Implement `Word` and `Line` granularity in `Diff.Compute`: encode, diff without the character re-diff, decode each diff to one substring of its source text; turns `Diff_GranularityTests` (4.4) green
- [x] 4.6 Write failing test `Diff_GranularityTests.CleanupKeepsTokenBoundaries` (semantic and efficiency at word and line level); then run the cleanups on the encoded diff before decoding, with `EditCost` in tokens and without the lossless boundary-scoring pass (internal flag on `DiffEngine.CleanupSemantic`)
- [x] 4.7 Write test `Diff_GranularityTests.TokenOverflowStaysValid` (70,000 distinct words, spec scenario "Overflow keeps the result valid") and make it pass
- [x] 4.8 Document on `MakeHumanReadable` and `OptimizeForMachineProcessing` that they work on characters and may move word or line boundaries

## 5. Structured patch apply

- [x] 5.1 Write failing tests `PatchApplyTests` for every structured-patch-apply scenario: empty list, one outcome per patch, the original's fuzzy example, exact, shifted exact (drift 9), padded patch near the start reported `Exact` with drift 9, fuzzy, failed (`NoMatch`), partial large deletion, result range of a shifted patch, result range shifted by a later patch, equal results on repeat, invalid settings
- [x] 5.2 Extend `DifferentialTests` so that for every case `Apply(...).Text` equals the original's `patch_apply` text and the fragment flags, in order, equal the original's boolean array
- [x] 5.3 Change `BitapAlgorithm.Match` to return an internal `(Index, Score)` (the final `scoreThreshold` when a match is found); keep `BitapAlgorithmTests` green and add `BitapAlgorithmTests.ExactAtLocationScoresZero` and `BitapAlgorithmTests.ScoreIsWithinThreshold`
- [x] 5.4 Carry the source patch index through `AddPadding` and `SplitMax`; record per-fragment padding lengths, status, failure reason, expected and actual start (padding excluded, design D5), score and edit distance; turns the status, location and score cases of `PatchApplyTests` (5.1) green
- [x] 5.5 Aggregate fragments into `PatchOutcome` (status rules, `FailureReason` of the first failed fragment, highest score, summed edit distance) and add `PatchApplyResult` with `AllApplied` and value equality; turns the partial, failed and repeat cases of `PatchApplyTests` green
- [x] 5.6 Track result ranges in the final text and adjust them after each later edit (shift, resize, extend per insertion or deletion; design D5); turns the result-range cases of `PatchApplyTests` green
- [x] 5.7 Replace the `Apply` overloads with `PatchList.Apply(text, MatchSettings?, PatchSettings?)` returning `PatchApplyResult`; update `PatchTests`, `OriginalTests` and the documentation snippets

## 6. Base-anchored edits

- [x] 6.1 Write failing tests `ChangeSetTests` for the canonical-form, `ToChangeSet` and `Apply` scenarios of the change-set spec (overlap and out-of-range rejected, touching edits combined, insertion at 6, word replacement at 4/3, round trip over the differential corpus at every granularity, wrong base length)
- [x] 6.2 Implement `TextEdit`, `ChangeSet` (`Create`, `Empty`, equality, `Apply`) and `DiffResult.ToChangeSet()`; turns the 6.1 tests green
- [x] 6.3 Write failing tests `ChangeSetMappingTests` for every `MapPosition` and `MapRange` scenario (association before and after, positions inside and at the end of deletions, unchanged, touched, modified and deleted ranges, out-of-range positions throw); then implement both with a binary search over the edits
- [x] 6.4 Write failing tests `ChangeSetCompositionTests` (edits in different places, an edit inside an earlier insertion, length mismatch, invert) and property tests `ChangeSetPropertyTests` (composition law, `Invert` round trip, mapping a position through `a.Compose(b)` equals mapping it through `a` then `b` for positions that touch no edit of the composition, and lies between the composed `Before` and `After` results otherwise); then implement `Compose` and `Invert`
- [x] 6.5 Write failing tests `ChangeSetMapThroughTests` for every `MapThrough` scenario (shifted, already applied, conflict, touching with both option values, base length mismatch); then implement `MapThrough` as one sweep
- [ ] 6.6 Benchmark `MapRange` (many edits), `Compose` and `MapThrough` in `ChangeSetBenchmarks`

## 7. Three-way merge

- [x] 7.1 Write failing tests `MergeTests` for every three-way-merge scenario: regions cover the base, changes in different places, one side unchanged, both sides equal, same-line conflict, `Resolve`, identical changes (`Both`), adjacent changes with both option values, insertions at the same point (different and identical), deletion against change, word versus line granularity, swapped sides, cancellation
- [x] 7.2 Write property tests `MergePropertyTests` over generated texts: regions cover the base; `Merge(b, b, t)` gives `t`; `Merge(b, x, x)` gives `x`; swapping sides swaps regions; with `Resolve(r => r.OursText)`, a merge where theirs equals base gives ours
- [x] 7.3 Implement `MergeOptions`, `MergeRegion`, `MergeRegionKind`, `MergeResult` (`Regions`, `HasConflicts`, `Conflicts`, `TryGetText`, `Resolve`); test `MergeResultTests` (`TryGetText` false with conflicts, `Resolve` order, value equality)
- [x] 7.4 Implement `Merge.Compute`: untimed diffs (semantic cleanup at character level only), change sets per side, conflicts from `ChangeSet.MapThrough` (design D6, D7), region strings created once, `MergeResult.Ours` and `Theirs`; turns `MergeTests` (7.1) and `MergePropertyTests` (7.2) green
- [x] 7.5 Write property test `MergePropertyTests.AgreesWithMapThrough` (spec scenario "Merge and MapThrough agree") and make it pass

## 8. Diff render model

- [x] 8.1 Write failing tests `UnifiedDiffTests` for every diff-render-model scenario: one changed line, identical texts, CRLF, two hunks with `ContextLines = 1`, one hunk with 3, negative context throws, word and character inline changes, `ToText` for a changed line, an insertion without context, missing final newline and file names, repeated creation
- [x] 8.2 Add a differential test `UnifiedDiffTests.HunkHeadersMatchGnuDiff` against checked-in expected outputs produced once with GNU diff (`diff -U<n>`) for a small corpus
- [x] 8.3 Implement `UnifiedDiff`, `DiffHunk`, `DiffLine`, `DiffLineKind`, `UnifiedDiffOptions` and hunk grouping on a line diff; turns the hunk, line-number and line-ending cases of `UnifiedDiffTests` (8.1) and `HunkHeadersMatchGnuDiff` (8.2) green
- [x] 8.4 Implement inline changes per deleted/inserted block, projected onto lines, line endings excluded; turns the inline cases of `UnifiedDiffTests` green
- [x] 8.5 Implement `ToText()` and `ToText(oldName, newName)`; turns the `ToText` cases of `UnifiedDiffTests` and `HunkHeadersMatchGnuDiff` green
- [x] 8.6 Write test `DiffListTests.PrettyHtmlUnchanged` (spec scenario) and add a remark to `PrettyHtml`'s XML doc pointing to `UnifiedDiff`

## 9. Benchmarks

- [ ] 9.1 Benchmark `Diff.Compute` at `Word` and `Line` granularity against `Character` on the speed-test files and on a large prose corpus that exceeds the word-token cap
- [ ] 9.2 Benchmark `Apply` 2.0 against the 1.0 baseline from 1.1 (exact, fuzzy and failing targets)
- [ ] 9.3 Benchmark `Merge.Compute` at `Line` and `Word` granularity (few changes, many changes, many conflicts)
- [ ] 9.4 Benchmark `UnifiedDiff.Create` with and without inline changes, including a fully rewritten file
- [ ] 9.5 Publish the results that back any statement in the docs in `docs/PERFORMANCE.md`; make no speed or allocation claim elsewhere without one

## 10. Docs and release notes

- [ ] 10.1 Update `docs/DIFFS.md` (options, granularity, token rules and limits, timeout versus cancellation), `docs/PATCHES.md`, `docs/FUZZY_PATCHING.md` (structured results, statuses, drift, score, edit distance), `docs/FORMATS.md` (unified diff text versus patch text; `PrettyHtml` kept), `docs/QUICKSTART.md`, `docs/index.md` and `README.md` to the 2.0 API
- [ ] 10.2 Add a `## 2.0.0` section to `docs/RELEASE_NOTES.md`: every break from proposal.md with its migration, the new features, and divergences V1 to V9 from design.md with their reasons
- [ ] 10.3 Update `docs/COMING_FROM_GOOGLE.md`: the function table for the 2.0 API, the line and word mode recipes now built in, `patch_apply`'s result mapping, and divergences V1 to V9
- [ ] 10.4 Add `docs/CHANGE_SETS.md` (edits, canonical form, mapping and association, compose, invert, `MapThrough`), `docs/MERGE.md` (merge, regions, conflict rules, `Resolve`), and `docs/RENDERING.md` (`UnifiedDiff`, hunks, inline changes, `ToText`); list all three in `docs/site.json` under the Guide section
- [ ] 10.5 Check every new ```` ```csharp ```` block compiles and its output comments hold (`DocumentationSnippetTests`), and the site builds without broken links

## 11. Finish

- [ ] 11.1 Run `openspec validate --all`
- [ ] 11.2 Run `dotnet test Net.Code.DiffMatchPatch.slnx -c Release` and make it pass
