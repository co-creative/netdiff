# structured-patch-apply Specification

## Purpose
TBD - created by archiving change v2-review-foundations. Update Purpose after archive.
## Requirements
### Requirement: Apply returns a structured result
`PatchList.Apply(string text, MatchSettings? matchSettings = null, PatchSettings? patchSettings = null)` SHALL return a `PatchApplyResult` with:
- `Text`: the resulting text;
- `Patches`: an `ImmutableArray<PatchOutcome>` with exactly one outcome per patch in the list, in list order;
- `AllApplied`: `true` when every outcome's status is `Exact` or `Fuzzy`.

All positions in the result SHALL be zero-based offsets in UTF-16 code units. They SHALL never include the padding that `Apply` adds around the text internally. A patch's *expected text* is the text of its equalities and deletions as the caller gave it, without the padding characters that `Apply` adds to the context of patches near the start or end of the text; statuses, locations and edit distances SHALL be defined on that expected text.

#### Scenario: Empty patch list
- **WHEN** an empty `PatchList` is applied to `"abc"`
- **THEN** `Text` is `"abc"`, `Patches` is empty and `AllApplied` is `true`

#### Scenario: One outcome per patch
- **WHEN** the patches from `"The quick brown fox jumps over the lazy dog."` to `"That quick brown fox jumped over a lazy dog."` (two patches) are applied to any text
- **THEN** `Patches` has two outcomes, with `PatchIndex` 0 and 1

### Requirement: Matching and resulting text are those of the original
The text produced by `Apply`, and whether each fragment applies, SHALL be the same as the original's `patch_apply` with the same `Match_Threshold`, `Match_Distance`, `Patch_DeleteThreshold` and `Patch_Margin`. The reporting in this capability SHALL be additive and SHALL NOT change which location is chosen or which edits are made.

#### Scenario: Differential test against the original
- **WHEN** a patch list and a target text from the differential test corpus are applied with `Apply` and with the original's `patch_apply`
- **THEN** `Text` equals the original's text, and the per-fragment success flags reported in the outcomes, in order, equal the original's boolean array

#### Scenario: The original's fuzzy example
- **WHEN** the patches from `"The quick brown fox jumps over the lazy dog."` to `"That quick brown fox jumped over a lazy dog."` are applied to `"The quick red rabbit jumps over the tired tiger."`
- **THEN** `Text` is `"That quick red rabbit jumped over a tired tiger."` and both outcomes have status `Fuzzy`

### Requirement: Status per patch
Each `PatchOutcome.Status` SHALL be one of:
- `Exact`: every fragment of the patch applied and its expected text occurs verbatim in the working text within the matched window (the window `Apply` chose, widened by the padding length on each side);
- `Fuzzy`: every fragment applied and at least one matched text differs from the expected text;
- `Partial`: the patch was split into fragments (because its expected text is longer than the 32-character match limit) and some, but not all, fragments applied;
- `Failed`: no fragment applied.

`PatchOutcome.FailureReason` SHALL be `None` for `Exact` and `Fuzzy`, and otherwise the reason of the first failed fragment: `NoMatch` (no location scored within `MatchThreshold`) or `ContentMismatch` (the ends of a large deletion matched but its content differs by more than `PatchDeleteThreshold`). `PatchOutcome.Fragments` SHALL list the outcome of each fragment, with one entry for a patch that was not split.

#### Scenario: Exact at the expected location
- **WHEN** the patches from `"Hello world."` to `"Hello brave world."` are applied to `"Hello world."`
- **THEN** `Text` is `"Hello brave world."`, the outcome's status is `Exact`, `FailureReason` is `None` and `Fragments` has one entry

#### Scenario: Fuzzy match
- **WHEN** the patches from `"Hello world."` to `"Hello brave world."` are applied to `"Hello wrld."`
- **THEN** `Text` is `"Hello brave wrld."`, the status is `Fuzzy` and `EditDistance` is greater than 0

#### Scenario: Failed patches
- **WHEN** the patches from `"The quick brown fox jumps over the lazy dog."` to `"That quick brown fox jumped over a lazy dog."` are applied to `"I am the very model of a modern major general."`
- **THEN** `Text` is unchanged, both outcomes have status `Failed` and `FailureReason` `NoMatch`, and `AllApplied` is `false`

#### Scenario: Partially applied large deletion
- **WHEN** the patches from `"x1234567890123456789012345678901234567890123456789012345678901234567890y"` to `"xabcy"` (one patch) are applied to `"x12345678901234567890---------------++++++++++---------------12345678901234567890y"`
- **THEN** `Text` is `"xabc12345678901234567890---------------++++++++++---------------12345678901234567890y"`, `Patches` has one outcome with status `Partial`, `Fragments` has two entries of which the first failed and the second applied, and `FailureReason` is not `None`

### Requirement: Expected and actual location, drift
Each outcome SHALL report `ExpectedStart`, the offset at which the caller's patch was expected (its `Start2` plus the drift of the patches applied before it, as `Apply` tracks it), and, when at least one fragment applied, `ActualStart`, the offset of the first character of the expected text of its first applied fragment (for an `Exact` fragment, where that text occurs; for a `Fuzzy` one, where the match maps it, clamped to the working text), and `Drift = ActualStart - ExpectedStart`. Both offsets SHALL index the working text: the input text with the earlier patches of the list applied. For a failed patch, `ActualStart` and `Drift` SHALL be `null`.

#### Scenario: Exact match at a shifted location
- **WHEN** the patches from `"Hello world."` to `"Hello brave world."` are applied to `"Preface. Hello world."`
- **THEN** `Text` is `"Preface. Hello brave world."`, the status is `Exact`, `ExpectedStart` is 0, `ActualStart` is 9 and `Drift` is 9

#### Scenario: Patch near the start of the text, padded internally
- **WHEN** the patches from `"The quick brown fox jumps over the lazy dog."` to `"That quick brown fox jumped over a lazy dog."` are applied to `"Preface. The quick brown fox jumps over the lazy dog."`
- **THEN** `Text` is `"Preface. That quick brown fox jumped over a lazy dog."`, the first outcome's status is `Exact` with `ExpectedStart` 0, `ActualStart` 9, `Drift` 9 and `EditDistance` 0, although its first fragment's context was padded internally

#### Scenario: Exact match at the expected location has no drift
- **WHEN** the patches from `"Hello world."` to `"Hello brave world."` are applied to `"Hello world."`
- **THEN** `ExpectedStart` is 0, `ActualStart` is 0 and `Drift` is 0

### Requirement: Match score and edit distance
For each applied fragment the outcome SHALL report `MatchScore`, the Bitap score of the chosen location (0.0 is an exact match at the expected location; higher is worse; never above `MatchThreshold`), and `EditDistance`: 0 for an `Exact` fragment, and otherwise the Levenshtein distance of the diff that `Apply` computes, to place the edits, between the fragment's pattern and the window of the same length at the match location. That value MAY count padding characters and characters of the window outside the true match; it SHALL be documented as the distance used to place the edits, not a minimal alignment. The patch-level `MatchScore` SHALL be the highest fragment score and `EditDistance` the sum over its applied fragments. Both SHALL be `null` for a failed patch.

#### Scenario: Exact match scores zero edit distance
- **WHEN** the patches from `"Hello world."` to `"Hello brave world."` are applied to `"Hello world."`
- **THEN** `EditDistance` is 0 and `MatchScore` is 0.0

#### Scenario: Shifted exact match scores its distance only
- **WHEN** the patches from `"Hello world."` to `"Hello brave world."` are applied to `"Preface. Hello world."`
- **THEN** `EditDistance` is 0 and `MatchScore` is greater than 0.0 and at most `MatchSettings.Default.MatchThreshold`

### Requirement: Result range in the output text
For each patch with at least one applied fragment the outcome SHALL report `ResultStart` and `ResultLength`: the range of the final `Text` that the matched text became after the patch's edits, adjusted for the edits of later patches. Here an *edit* is one insertion or deletion that a later patch makes in the working text (one `Insert` or `Delete` diff of the patch, at the position where `Apply` places it), not the later patch's whole matched window. A later edit that ends at or before the start of the range (including an insertion at its start) SHALL shift it; a later edit inside it SHALL grow or shrink it; a later edit that overlaps an end of the range SHALL extend the range to cover the edit's result. For a failed patch both SHALL be `null`.

#### Scenario: Result range of a shifted patch
- **WHEN** the patches from `"Hello world."` to `"Hello brave world."` are applied to `"Preface. Hello world."`
- **THEN** `ResultStart` is 9, `ResultLength` is 18, and `Text.Substring(9, 18)` is `"Hello brave world."`

#### Scenario: Result range shifted by a later patch
- **WHEN** a list made of the patches from `"Hello world."` to `"Hello brave world."` followed by the patches from `"Hello brave world."` to `"Oh, Hello brave world."` is applied to `"Hello world."`
- **THEN** `Text` is `"Oh, Hello brave world."`, the first outcome's `ResultStart` is 4 and its `ResultLength` is 18, and the second outcome's `ResultStart` is 0

### Requirement: Deterministic, immutable results
`PatchApplyResult` and `PatchOutcome` SHALL be immutable and safe to share between threads. Applying the same patch list to the same text with the same settings SHALL give equal results, and `PatchApplyResult` SHALL have value equality (its outcome arrays compared element by element).

#### Scenario: Repeated application gives equal results
- **WHEN** the same patch list is applied twice to `"The quick red rabbit jumps over the tired tiger."` with the default settings
- **THEN** the two `PatchApplyResult` values are equal

### Requirement: Settings are validated
`Apply` SHALL throw `ArgumentNullException` for a null `text`, and `ArgumentOutOfRangeException` for a `MatchThreshold` or `PatchDeleteThreshold` outside [0, 1], a negative `MatchDistance` or a negative `PatchMargin`.

#### Scenario: Invalid threshold
- **WHEN** a patch list is applied with `new MatchSettings(1.5f, 1000)`
- **THEN** `Apply` throws `ArgumentOutOfRangeException`

