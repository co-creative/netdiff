## Context

Net.Code.DiffMatchPatch 1.0.0 ports Neil Fraser's diff-match-patch to a static, immutable C# API on a range-based diff engine (`DiffEngine` works on `DiffRange`s into the two texts and creates strings once, for the result). Its surface follows the original's functions: character diffs with an optional line speed-up (`checklines`), two cleanups, the delta and patch text formats, and `Apply`, which returns the patched text and one `bool` per internal fragment.

The 2.0 target is an application in which agents propose text changes and people review them. That needs four things the 1.0 surface lacks: word and line diffs, application results that say what happened, a three-way merge with explicit conflicts, and a presentation model. A later change adds a Proposal review type on top (stable change ids, accept/reject, rebase, scope checks); this change provides its foundations and does not specify it.

Constraints: `netstandard2.1`; `System.Collections.Immutable` is the only dependency; immutable results; low allocation in the diff engine; the original is the reference for algorithms and formats, and every divergence is recorded; no performance claim without a BenchmarkDotNet result in `docs/PERFORMANCE.md`. The user has accepted API breaks, so this is 2.0.0.

What the 1.0 code shows (read for this design):
- `PatchList.Apply` pads the text, splits patches longer than 32 characters (`SplitMax`) into fragments and fills `bool[]` per fragment, so a caller cannot map results back to its own patches.
- `BitapAlgorithm.Match` returns an index only; its score is computed and discarded.
- The Levenshtein distance is computed only for imperfect matches, over a window of the expected text's length in the padded text.
- `LineToCharCompressor` maps lines to `char`s with a cap of `char.MaxValue * 2 / 3` distinct lines for text1 and `char.MaxValue` in total; the remainder becomes one line, as in the original.
- `Diff.Compute` uses the `CancellationToken` as the time limit: `DiffEngine.FindMiddleSnake` checks `token.IsCancellationRequested` and breaks out of the search, so a cancelled token gives a non-minimal diff and does not throw. A separate `optimizeForSpeed` flag (set when a timeout is given) enables the half-match split.
- `BitapAlgorithm.Match` lowers its `scoreThreshold` to the score of each better match it finds, so on return the threshold is the score of the chosen location.
- `Apply` pads the first and last patch's context with control characters (`AddPadding`) when it is shorter than `PatchMargin`, so the internal pattern and start of such a patch differ from the caller's.
- `ImmutableListWithValueSemantics<T>` is public because `Patch.Diffs` and the patch-returning methods expose it.

## Goals / Non-Goals

**Goals:**
- Word and line diffs as an option of `Diff.Compute`, with tokens defined precisely and every diff boundary on a token boundary.
- `Apply` that reports, per input patch, status, location, drift, score, edit distance and result range, with matching and output identical to the original.
- `Merge.Compute` over text with explicit, rule-based conflicts and a region model that the Proposal type can build on.
- `UnifiedDiff`: hunks, line numbers, inline changes and a unified diff text.
- A consistent 2.0 surface: one diff list type, one patch list type, options records, validated arguments, no public helpers.

**Non-Goals:**
- The Proposal review type, structured documents, UAX #29 segmentation, side-by-side rows or HTML beyond `PrettyHtml`, parsing unified diffs, a public `match_main`, and changes to the algorithms or text formats. See proposal.md for the reasons.

## Decisions

### D1. One `Diff.Compute` with a `DiffOptions` record
`Diff.Compute(text1, text2, DiffOptions? options = null, CancellationToken cancellationToken = default)`. `DiffOptions` is a `sealed record` with `Granularity` (`Character`), `Cleanup` (`None`), `EditCost` (4), `LineSpeedup` (`true`) and `Timeout` (`TimeSpan?`, `null`).
- The time limit and cancellation are separated. In 1.0 the token was the time limit; a cancelled token degraded the diff. In 2.0 `Timeout` degrades (as the original's `Diff_Timeout` does), and cancellation throws `OperationCanceledException`. Internally the engine keeps one check in `FindMiddleSnake`: the timeout becomes a deadline (`Stopwatch` timestamp) that breaks out of the search as today, and the token is checked in the same place and throws.
- `optimizeForSpeed` goes: `Timeout != null` enables the half-match split, which is exactly the original's rule (`diff_halfMatch` runs only when `Diff_Timeout > 0`). Without a timeout the result is the minimal Myers diff, which D4 relies on.
- Alternatives: keep the float-seconds overloads (rejected: two overloads with `checklines`/`checkLines` casing, and a timeout that can't be told apart from cancellation); separate methods per granularity (`Diff.ComputeWords`) (rejected: multiplies overloads; options carry to `Merge` and `UnifiedDiff`).

### D2. Granularity by token-to-char encoding, generalizing the line compressor
`LineToCharCompressor` becomes an internal `TokenCompressor` with a tokenizer for lines and one for words. Tokens are stored as ranges of their source text (no substring per token), hashed with the existing `OrdinalHash`, and encoded as one `char` each. The engine diffs the two encoded strings with the character algorithm, runs the requested cleanup on the encoded diff (so it can only move boundaries between tokens), and decodes. Decoding maps each encoded diff to a range of `text1` (equal, delete) or `text2` (insert) by token offsets, so each result `Diff.Text` is one `Substring`; no `StringBuilder` concatenation as in the 1.0 `CharsToLines`.
- `Line` granularity does not run the character re-diff that `LineSpeedup` runs; that is the difference between a line diff and the line speed-up. This follows the original's "line mode" recipe (diff_linesToChars, diff_main without checklines, diff_charsToLines).
- Token cap: kept from the original (43,690 distinct tokens for text1, 65,535 in total; the rest of the text becomes one token). For lines this is the original's behaviour. For words it is reached by large texts (tens of thousands of distinct words); the result stays correct but the tail is diffed as one token. See Open Questions.
- `EditCost` for `Efficiency` cleanup at token level counts tokens.
- The semantic cleanup at token level skips `CleanupSemanticLossless`. That step scores boundaries by looking at the characters on either side (white space, punctuation, line breaks); on encoded tokens those are arbitrary `char` values, so its scores would be noise. The equality elimination and overlap extraction of `CleanupSemantic` work on lengths and equality only, which mean the same on tokens. `DiffEngine.CleanupSemantic` gets an internal flag to skip the lossless pass.
- Alternatives: make `DiffEngine` generic over `int` tokens (rejected for now: touches every hot loop of the engine and its span-based prefix/suffix helpers; revisit if the cap matters in practice); word diff by character diff plus boundary snapping (rejected: no boundary guarantee, and snapping can merge unrelated edits).
- Complexity: tokenizing is O(n) with one dictionary lookup per token; the diff is the Myers O((N+D)·D) on token counts, which for text is usually far smaller than character counts. Allocation: one token-range array per text (pooled), the dictionary, two encoded strings of token length, and the result strings. Speed and allocation versus character mode are measured, not claimed (tasks 9.x).

### D3. Word tokens: Unicode categories via `CharUnicodeInfo`, not UAX #29
Rules as in the diff-granularity spec: runs of letters, marks, numbers and connector punctuation; single ideographs and kana; line breaks (`\r\n`, `\n`, `\r`); runs of other white space; every other code point alone. Code points are read with `CharUnicodeInfo.GetUnicodeCategory(string, int)`, which handles surrogate pairs on netstandard2.1 (`System.Text.Rune` is not in netstandard2.1).
- Ideographic and kana ranges, each code point one token: U+2E80–U+2FDF, U+3005–U+3007, U+3021–U+3029, U+3038–U+303B, U+3040–U+309F, U+30A0–U+30FF, U+31F0–U+31FF, U+3400–U+4DBF, U+4E00–U+9FFF, U+F900–U+FAFF, U+FF66–U+FF9F, U+20000–U+3FFFF. Without this rule a Chinese or Japanese sentence would be one token. Hangul is written with spaces and stays in rule 1.
- Why not UAX #29: it needs the Word_Break property table and rule engine. netstandard2.1 has neither, and adding them means a dependency (ICU or a package) or a large embedded table, which the package rules forbid without strong reason. The category rule is close to what people perceive as words for spaced scripts and keeps the concatenation guarantee.
- Known limits, documented: `don't` is three tokens (`don`, `'`, `t`), `3.14` is three, emoji ZWJ sequences split into their code points, and Thai, Lao, Khmer and Burmese (no spaces) give whole phrases as tokens. Categories come from the running .NET version's Unicode data, so newly assigned characters may tokenize differently across runtimes.
- Line breaks are tokens of their own, not white space, so a word change never merges across lines.

### D4. `Character` granularity stays bit-for-bit the original
Default options give the 1.0 and original `diff_main` result (with `checklines` = `LineSpeedup`). The differential tests against `DiffMatchPatch.Original.cs` keep running on the 2.0 API.

### D5. `Apply` reports per input patch, with fragments
`PatchList.Apply(text, MatchSettings? = null, PatchSettings? = null)` returns `PatchApplyResult(Text, ImmutableArray<PatchOutcome> Patches)`, `AllApplied` derived. `PatchOutcome`: `PatchIndex`, `Status` (`Exact`, `Fuzzy`, `Partial`, `Failed`), `FailureReason` (`None`, `NoMatch`, `ContentMismatch`), `ExpectedStart`, `ActualStart?`, `Drift?`, `MatchScore?`, `EditDistance?`, `ResultStart?`, `ResultLength?`, `Fragments` (`ImmutableArray<PatchFragmentOutcome>` with the same per-fragment fields).
- Per input patch: the caller's patch list is what a reviewer sees; fragments are an artefact of the 32-bit Bitap limit. `SplitMax` and `AddPadding` carry the source index of each fragment (internal struct), so the loop can attribute results. `Partial` is added because a split patch can half-apply (the original's own test "big delete, big change 1" does), and reporting that as either success or failure would hide it.
- Padding is excluded from everything reported. Each fragment keeps how many padding characters `AddPadding` put in front of and behind its context. `ExpectedStart` is computed from the caller's patch (`Start2` plus the running delta), not from the padded fragment, so it is never negative. A fragment is `Exact` when its unpadded expected text occurs verbatim in the matched window widened by the padding length on each side; that occurrence gives `ActualStart`. This matters: for a patch near the start of the text (the original's fox example has only `"Th"` before its first change), the padded pattern does not match verbatim at a drifted location, and 1.0 takes the imperfect-match path, although the caller's text is there unchanged. The edits and the output are not affected; only the report.
- Exact vs fuzzy is content equality of the matched text; location is reported separately as `Drift`. A patch found verbatim 9 characters away is `Exact` with `Drift` 9. Alternative: define `Exact` as "same content at the same place" (rejected: conflates two facts a reviewer wants separately).
- Coordinates: UTF-16 offsets; `ExpectedStart`/`ActualStart` index the working text (input with earlier patches applied, padding removed), matching how the algorithm proceeds; `ResultStart`/`ResultLength` index the final text. Result ranges are kept in a list and adjusted after each later edit, where an edit is one insertion or deletion a later patch makes (shift if the edit ends at or before the range start, resize if inside, extend if it overlaps an end). That is O(P · E) for P patches and E edits; patch lists for review are short, and the work is integer arithmetic.
- Score: `BitapAlgorithm.Match` returns an internal `(int Index, double Score)` instead of an index. The score it already computes for the chosen location is kept; selection logic is unchanged. For a deletion longer than 32 characters, head and tail are matched separately; the fragment score is the higher of the two.
- Edit distance: for an exact fragment it is 0 without computing anything. For an imperfect match it is the Levenshtein of the diff that `Apply` already computes between the expected text and the window of the same length at the match location. It is reported as computed, so it can count characters of the window that are not part of the true match; documented as "the distance used to place the edits", not a minimal alignment.
- Allocation: one builder for outcomes, one small array per split patch; no change to the 1.0 string building in the loop (one new string per applied patch, as in 1.0 and the original). Replacing that with a `StringBuilder` is a separate optimization and would need its own benchmark.
- Alternatives: keep `(string, bool[])` and add a second method (rejected: user accepted breaks; two ways to apply is worse); report fragments only (rejected: unusable for review).

- Implementation notes (decided while implementing 5.x): the result types are `PatchApplyResult`, `PatchOutcome`, `PatchFragmentOutcome`, `PatchApplyStatus` and `PatchFailureReason`, sealed records without `Deconstruct`, so 1.0 code `var (text, applied) = ...` fails to compile instead of changing meaning. A patch's result range is the union of its applied fragments' ranges; its `ActualStart` is that of its first applied fragment. A patch that yields no fragments is reported `Exact` with no locations. The fuzzy edit distance is the Levenshtein of the placement diff before `CleanupSemanticLossless`. **Fix:** `AddPadding` now pads a single patch's end after its front, as the original does; 1.0 padded the end from the unpadded diffs, which differed for a patch that is one short equality (release notes: a 1.0 bug fix towards the original).

### D6. Three-way merge on change sets
`Merge.Compute(baseText, ours, theirs, MergeOptions? = null, CancellationToken = default)`. `MergeOptions`: `Granularity` (`Line`), `AdjacentChangesConflict` (`true`).
1. Diff base→ours and base→theirs at the granularity, with no time limit. Cleanup: `None` for `Line` and `Word` (tokens are already meaningful), `Semantic` for `Character` (reduces coincidental one-character equalities that would split one change into several and create spurious conflicts).
2. Convert each diff to a `ChangeSet` (design D7) and decide conflicts with `ChangeSet.MapThrough`. Internally the edits are ranges into the base and the side text; strings are created only for the regions returned.
3. Sweep the two sorted edit lists once. Two edits conflict when their base ranges overlap, when one is an insertion strictly inside the other, or when both are insertions at the same offset; when they touch, they conflict if `AdjacentChangesConflict`. Conflicting edits are grouped transitively into one region spanning their union. For each group, the ours text is the base span with ours' edits applied, likewise theirs. Equal texts give `Both`; otherwise `Conflict`.
4. Fill the gaps with `Unchanged`, and single-side edits with `Ours`/`Theirs`; combine adjacent regions of the same non-conflict kind.
- Conflict text: `TryGetText` returns false when there are conflicts; `Resolve(Func<MergeRegion, string>)` takes the caller's decision. No conflict markers are written by the library. Alternatives: merged text with base content in conflict regions (rejected: a silent choice that looks like a result); git-style markers (rejected as the default: presentation, and ambiguous when the text contains marker-like lines; a caller can produce them with `Resolve`).
- Adjacent changes conflict by default because that is what git and diff3 do, and a reviewer who changed line 3 should see that someone also changed line 4. At `Word` granularity the default is less noisy than it sounds: two different words separated by a space do not touch, because the space is an unchanged token.
- Default granularity `Line`: predictable, like git, and what people expect of "merge". `Word` is one option away and merges edits within a paragraph. See Open Questions.
- Determinism: untimed diffs; the sweep is order-defined; ties between an insertion and a touching edit place the insertion first (only reachable with `AdjacentChangesConflict = false`). Symmetry follows from computing each side's diff independently of the other.
- Complexity: two diffs O((N+D)·D) plus an O(E_ours + E_theirs) sweep. Allocation: the edit arrays and the region strings.
- This has no counterpart in the original (divergence V3).

### D7. `ChangeSet` with position mapping is the primitive
`readonly record struct TextEdit(int Start, int Length, string NewText)` and a sealed, immutable `ChangeSet(BaseLength, Edits)` in canonical form (sorted, no overlap, touching edits combined, no empty edits). Operations: `Apply`, `MapPosition(position, Association)`, `MapRange`, `Compose`, `Invert(baseText)` and `MapThrough(other)`; `DiffResult.ToChangeSet()` creates one.
- Why mapping is the primitive: rebase (map each change through the base's own edits), scope checks after rebase (map the scope ranges), provenance across rounds (compose the rounds' change sets) and three-way merge (map one side's edits through the other's, overlaps are conflicts) are all the same operation. CodeMirror 6 (`ChangeSet`, `mapPos` with `assoc`) and ProseMirror (`Mapping`, `StepMap`) are built on it and show the model holds up for editors with concurrent changes. Building merge on it gives merge and the review Proposal's rebase one conflict rule, stated once (`MapThrough`).
- Insertion association: an empty range has no width, so "which side of an insertion at the same point does it end up on" must be stated. `Association.Before` attaches a position to the character before it, `After` to the character after it, as CodeMirror's `assoc` -1 and 1.
- Canonical form combines touching edits, so two change sets with the same effect on the same base compare equal. Change identity (needed by the Proposal) is not a property of a change set; the Proposal keeps its own changes with ids and builds change sets from them when it applies or maps.
- `MapThrough` returns an outcome per edit (`Mapped`, `AlreadyApplied`, `Conflict`) and is what `Merge.Compute` uses; merge regions are a presentation of those outcomes over the base.
- Complexity: `MapPosition` and `MapRange` binary-search the edits (O(log E)); `Compose` and `MapThrough` are one merge-like sweep over both edit lists (O(E₁ + E₂)); `Apply` and `Invert` build one string (O(E + n)). Allocation: the edits array, and for `Compose` the concatenated replacement texts.
- Alternatives: separate `TextEdit` list with `ToEdits()` and no mapping (the first draft of this design; rejected: rebase and scope checks would each reimplement mapping); expose `Patch` as the change unit (rejected: patches carry context and fuzzy semantics, wrong for anchored review changes); an operational-transform library (rejected: a dependency, and plain text needs only this small part).

- Implementation notes (decided while implementing 6.x): a position anywhere in the closed range `[Start, End]` of an edit maps to the start of the replacement with `Before` and to its end with `After` (unlike CodeMirror's `mapPos`; the MapThrough scenarios require it); it is deleted only strictly inside. Insertions at the same offset given to `Create` are combined in the order given, an insertion sorting before a replacement at the same offset. Mapping through `a.Compose(b)` equals mapping through `a` then `b` only for positions that touch no edit of the composition: composing merges the steps' edits, so at an edit the step-by-step result lies between the composed `Before` and `After` results. Merge (D6) uses the internal conflict sweep behind `MapThrough` (`ChangeSet.FindConflicts`), so both share one conflict rule.

### D8. `UnifiedDiff` render model, and `PrettyHtml` stays
Included because a review UI's main job is showing changes, and every app would otherwise rebuild hunks, line numbers and inline highlights from a flat diff or parse `PrettyHtml`.
- Built from a `Line` granularity diff without cleanup (minimal line diff, as GNU diff). Lines are ranges into the two texts; `DiffLine.Text` is created once per shown line. Context grouping as GNU (`2 × ContextLines` rule).
- Inline changes: for each block of deleted lines followed by inserted lines, diff the block texts (line endings included in the diff input so offsets line up, but excluded from the reported ranges) at `InlineGranularity` with `Semantic` cleanup, and project the change ranges onto lines. Pairing whole blocks rather than line by line handles lines that were split or joined.
- `ToText()` writes GNU unified hunks so the same model serves agents and tools. It is not the original's patch text (which is character-based and URL-encoded) and `PatchList.Parse` does not read it.
- `PrettyHtml` stays unchanged: it is one of the original's functions, costs nothing to keep, and removing it would add a migration item with no gain. It is documented as the original's rendering; the render model is the supported path. Alternative: remove it (rejected for those reasons).
- Complexity: line diff O((L+D)·D) in lines; inline diffs bounded by the size of changed blocks. A fully rewritten large file gives one large inline diff; it honours the cancellation token. Measured in tasks 9.x.

### D9. API clean-up for 2.0
- `PatchList` becomes a sealed immutable class (`IReadOnlyList<Patch>`, `IEquatable<PatchList>`, value equality, `Empty`, `Create(IEnumerable<Patch>)`) with `ToText`, `Apply`, static `Parse`. It replaces `ImmutableListWithValueSemantics<Patch>`, which becomes internal (or is removed if unused).
- `Patch` becomes a `sealed record` (1.0: unsealed) with `Diffs` as `ImmutableArray<Diff>` and `Equals`/`GetHashCode` overridden to compare diffs element by element, so `Patch` keeps its 1.0 value equality.
- `DiffResult` is the one diff list type: returned by `Diff.Compute`, `MakeHumanReadable`, `OptimizeForMachineProcessing` and `FromDelta`. It gets value equality and `DiffResult.Create`; its public constructors go (one validated factory instead of two constructors that differ only by argument type). `FromDelta` builds eagerly, so a bad delta throws at the call.
- `Patch.Compute(text1, text2, PatchOptions?, CancellationToken)` with `PatchOptions(Timeout, EditCost = 4, Margin = 4)`; `Patch.FromDiffs(diffs)` and `Patch.FromDiffs(text1, diffs, int patchMargin = 4)` return `PatchList`, built eagerly (the 1.0 iterator held `ArrayPool` buffers across `yield`, which leaks them if the caller stops enumerating). Patch creation keeps the 1.0 cleanups (semantic, then efficiency) at character level; word-level patches can be made with `Patch.FromDiffs` from a word diff.
- `short` becomes `int` (framework design guidelines; `short` saved nothing).
- Internal: `Patch.Bump`, `StartsWith`, `EndsWith`, `IsEmpty`, `Diff.IsLargeDelete`; removed: `Diff.Empty`. `Diff.Text` returns `""` for `default(Diff)` instead of `null`.
- Kept: `Operation` and its values (`'-'`, `'+'`, `' '`), `MatchSettings`, `PatchSettings` (with `int PatchMargin`), `DiffList` as the extension class (`Text1`, `Text2`, `ToDelta`, `FromDelta`, `PrettyHtml`, `MakeHumanReadable`, `OptimizeForMachineProcessing`).
- All public members validate arguments; all public members get XML docs.

### D10. Immutability and thread safety
Every new public type is a `sealed record` or `readonly record struct` whose collections are `ImmutableArray<T>`; records holding arrays override equality to compare elements. All entry points are static and keep no shared mutable state (pooled buffers are rented and returned within one call). Results can be shared between threads without locking.

### Divergences from the original diff-match-patch
Each is recorded in `docs/RELEASE_NOTES.md` (task 10.2) and, where relevant, `docs/COMING_FROM_GOOGLE.md`.
- **V1. Word and line granularity** are public options. The original has line mode only as a documented recipe and word mode as an exercise. Reason: review needs readable diffs; tokens are defined so results are stable.
- **V2. `Apply` reports per input patch** with fragments and a `Partial` status; the original returns a `bool` per fragment. Reported status and positions ignore the internal padding, so a verbatim match is `Exact` even where the original's code takes its imperfect-match path. The text and per-fragment success are identical. Reason: callers must be able to map results to their own patches, and "exact" must mean the caller's text was found unchanged.
- **V3. Three-way merge, `ChangeSet` and `UnifiedDiff`** have no counterpart. Reason: the review use case.
- **V4. Cancellation throws** instead of acting as the time limit; the time limit is `DiffOptions.Timeout`. The original has no cancellation. Reason: a cancelled operation must not look like a valid, merely non-minimal, result.
- **V5. `FromDelta` validates eagerly**; same exceptions, raised at the call.
- **V6. Argument validation** throws `ArgumentException`s where the original fails later or misbehaves.

- **V7. Patch margin 0** makes patches without context. The original loops forever in `patch_addContext` with `Patch_Margin = 0`. Reason: a valid argument must not hang.
- **V8. Patch margin is capped below half the Bitap width** (`PatchMargin` < 16): `Apply` validates it and throws `ArgumentOutOfRangeException`. With a margin of 16 or more, `patch_splitMax` makes no progress and loops forever, in 1.0 and in the original. Reason: a hang is worse than an argument error.
- **V9. Line speed-up results are 1.0's, not the original's.** With `LineSpeedup = true` the result differs from the C# original's `diff_main` for 178 of the 1,200 pairs in the differential corpus, mostly in how equalities are split, in a few cases in where an edit sits. Both results are valid diffs. This is the 1.0 behaviour (pinned by a hash test) and is not changed in 2.0; D4's bit-for-bit guarantee holds for character mode (`LineSpeedup = false`).

## Risks / Trade-offs

- [Word token cap of 65,535 distinct tokens] → For very large texts the tail is diffed as one token. The result stays valid; documented; benchmark with a large corpus; Open Question on a generic engine.
- [Unicode categories differ across .NET versions] → Word tokens of newly assigned characters may differ between runtimes; documented; tests use characters stable since Unicode 6.
- [Character-level merge depends on diff alignment] → Ambiguous alignments (`"aa"` → `"aaa"`) can place an insertion where a person would not; mitigated by `Line` default, semantic cleanup at character level and conflicting adjacent changes by default.
- [Edit distance over a fixed window] → It can overcount for fuzzy matches; documented as the value used to place the edits, not a minimal distance.
- [`Partial` status adds a state callers must handle] → `AllApplied` gives the simple answer; docs show a switch over all four statuses.
- [Large API break] → A migration table in release notes and COMING_FROM_GOOGLE.md; every doc sample compiles in `DocumentationSnippetTests`.
- [Inline diff of a large rewritten block is slow] → Honours cancellation; measured; an option to cap it can follow if the benchmarks show the need.

## Migration Plan

1. Work on a `v2` branch; the 1.0 line stays releasable from `master` history for fixes (1.0.x).
2. Implement in task order: API clean-up first (so the new features land on the final types), then granularity, apply, edits and merge, render model, docs, benchmarks.
3. Set the package version to 2.0.0. No `[Obsolete]` shims: the old signatures would collide with the new ones, and the user has accepted breaks.
4. Release only with explicit approval (AGENTS.md); rollback is "don't publish" or unlist 2.0.0; 1.0.0 stays on nuget.org.

## Open Questions

- Should `DiffEngine` work on `int` tokens to remove the 65,535 cap for word mode? Decide after the word-mode benchmark on a large corpus.
- Should `Merge` default to `Word` granularity for prose and contracts? `Line` chosen for predictability; the Proposal change may want `Word`.
- Should `AdjacentChangesConflict` default to `false` at `Word` granularity? Kept `true` everywhere for one simple rule.
- Resolved: a public fuzzy `Match` API is added by `review-proposal-model`, which needs it to anchor agent edits.
- Resolved: `Patch` carries no id. Ids live on the Proposal's own changes (`review-proposal-model`); a `ChangeSet` is an identity-free value.
