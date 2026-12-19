# three-way-merge Specification

## Purpose
TBD - created by archiving change v2-review-foundations. Update Purpose after archive.
## Requirements
### Requirement: Three-way merge produces regions over the base text
`Merge.Compute(string baseText, string ours, string theirs, MergeOptions? options = null, CancellationToken cancellationToken = default)` SHALL return a `MergeResult` whose `Regions` are an ordered `ImmutableArray<MergeRegion>`. The regions SHALL cover the base text: their `BaseText` values, concatenated in order, SHALL equal `baseText`, and each region's `BaseStart` SHALL equal the sum of the `BaseLength` of the regions before it. Each region SHALL carry `Kind`, `BaseStart`, `BaseLength`, `BaseText`, `OursText`, `TheirsText`, `OursStart` and `TheirsStart` (offsets in `ours` and `theirs`). `Kind` SHALL be one of:
- `Unchanged`: neither side changed this part;
- `Ours`: only ours changed it;
- `Theirs`: only theirs changed it;
- `Both`: both sides changed it to the same text;
- `Conflict`: both sides changed it, to different texts.

Adjacent regions of the same kind other than `Conflict` SHALL be combined.

#### Scenario: Regions cover the base
- **WHEN** `Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n")` is called
- **THEN** the regions are `Ours` (base `"a\n"`, ours `"A\n"`), `Unchanged` (`"b\nc\n"`) and `Theirs` (base `"d\n"`, theirs `"D\n"`), and their `BaseText` values concatenate to `"a\nb\nc\nd\n"`

### Requirement: Merged text without conflicts
When no region is a `Conflict`, `MergeResult.HasConflicts` SHALL be `false` and `MergeResult.TryGetText(out string text)` SHALL return `true` with the merged text: for each region in order, `BaseText` for `Unchanged`, `OursText` for `Ours` and `Both`, `TheirsText` for `Theirs`.

#### Scenario: Changes in different places merge
- **WHEN** `Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n")` is called
- **THEN** `HasConflicts` is `false` and `TryGetText` gives `"A\nb\nc\nD\n"`

#### Scenario: One side unchanged
- **WHEN** `Merge.Compute(b, b, theirs)` is called for any texts `b` and `theirs`
- **THEN** `HasConflicts` is `false` and `TryGetText` gives `theirs`

#### Scenario: Both sides equal
- **WHEN** `Merge.Compute(b, x, x)` is called for any texts `b` and `x`
- **THEN** `HasConflicts` is `false` and `TryGetText` gives `x`

### Requirement: Conflicts are explicit, never resolved silently
When any region is a `Conflict`, `HasConflicts` SHALL be `true`, `Conflicts` SHALL list the conflict regions in order, and `TryGetText` SHALL return `false` with a `null` text. The library SHALL NOT choose a side, order two insertions, or fall back to fuzzy matching for a conflict. `MergeResult.Resolve(Func<MergeRegion, string> resolveConflict)` SHALL return the merged text with each conflict replaced by what the caller's function returns for it.

#### Scenario: Both sides change the same line differently
- **WHEN** `Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n")` is called
- **THEN** `HasConflicts` is `true`, and `Conflicts` holds one region with `BaseText` `"b\n"`, `OursText` `"B1\n"` and `TheirsText` `"B2\n"`

#### Scenario: Caller resolves a conflict
- **WHEN** `Resolve(c => c.TheirsText)` is called on the result of `Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n")`
- **THEN** it returns `"a\nB2\nc\n"`

### Requirement: Conflict rules
Each side's changes SHALL be the edits of its diff from the base as a change set (see `ToChangeSet` in the change-set capability), computed without a time limit, with `DiffCleanup.None` at `Line` and `Word` granularity and `DiffCleanup.Semantic` at `Character` granularity. Two edits from different sides SHALL be in conflict when their base ranges overlap (they share at least one base character), when one is an insertion strictly inside the other's range, or when both are insertions at the same base offset. Edits whose base ranges only touch (one ends where the other starts) SHALL conflict when `MergeOptions.AdjacentChangesConflict` is `true`, the default, and SHALL be merged when it is `false`; an insertion at the start or end of the other side's range counts as touching. Edits that are in conflict, directly or through a chain of conflicting edits, SHALL form one region spanning the union of their base ranges. A region formed this way whose ours text and theirs text are equal SHALL have kind `Both`, not `Conflict`.

#### Scenario: Identical changes on both sides
- **WHEN** `Merge.Compute("a\nb\nc\n", "a\nB\nc\n", "a\nB\nc\n")` is called
- **THEN** there is no conflict, the changed region has kind `Both`, and the merged text is `"a\nB\nc\n"`

#### Scenario: Adjacent changes conflict by default
- **WHEN** `Merge.Compute("a\nb\nc\nd\n", "a\nB\nc\nd\n", "a\nb\nC\nd\n")` is called
- **THEN** there is one conflict with `BaseText` `"b\nc\n"`, `OursText` `"B\nc\n"` and `TheirsText` `"b\nC\n"`

#### Scenario: Adjacent changes merge when allowed
- **WHEN** the same texts are merged with `new MergeOptions { AdjacentChangesConflict = false }`
- **THEN** there is no conflict and the merged text is `"a\nB\nC\nd\n"`

#### Scenario: Different insertions at the same point
- **WHEN** `Merge.Compute("a\nc\n", "a\nb1\nc\n", "a\nb2\nc\n", new MergeOptions { AdjacentChangesConflict = false })` is called
- **THEN** there is one conflict with `BaseStart` 2, `BaseLength` 0, `OursText` `"b1\n"` and `TheirsText` `"b2\n"`

#### Scenario: Identical insertions at the same point
- **WHEN** `Merge.Compute("a\nc\n", "a\nb\nc\n", "a\nb\nc\n")` is called
- **THEN** there is no conflict and the merged text is `"a\nb\nc\n"`, with `"b\n"` once

#### Scenario: Deletion against a change
- **WHEN** `Merge.Compute("a\nb\nc\n", "a\nc\n", "a\nB\nc\n")` is called
- **THEN** there is one conflict with `BaseText` `"b\n"`, `OursText` `""` and `TheirsText` `"B\n"`

### Requirement: Merge granularity
`MergeOptions.Granularity` SHALL select the `DiffGranularity` of both diffs; the default SHALL be `Line`. All offsets SHALL be UTF-16 code units, and every region boundary SHALL fall on a token boundary of that granularity.

#### Scenario: Word granularity merges changes within a line
- **WHEN** `Merge.Compute("The cat sat on the mat.", "The black cat sat on the mat.", "The cat sat on the red mat.", new MergeOptions { Granularity = DiffGranularity.Word })` is called
- **THEN** there is no conflict and the merged text is `"The black cat sat on the red mat."`

#### Scenario: Line granularity conflicts on the same line
- **WHEN** the same three texts are merged with the default options
- **THEN** there is one conflict covering the whole line

### Requirement: Merge is deterministic and symmetric
Merge SHALL compute its diffs without a time limit, so its result depends only on its inputs and options. Cancellation SHALL throw `OperationCanceledException`; it SHALL NOT give a partial or degraded result. Swapping `ours` and `theirs` SHALL give the same regions with `Ours` and `Theirs` kinds, texts and offsets swapped. `MergeResult` and `MergeRegion` SHALL be immutable and safe to share between threads.

#### Scenario: Swapped sides
- **WHEN** `Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n")` and `Merge.Compute("a\nb\nc\n", "a\nB2\nc\n", "a\nB1\nc\n")` are called
- **THEN** both have one conflict on base `"b\n"`, with `OursText` and `TheirsText` swapped

#### Scenario: Cancelled merge
- **WHEN** `Merge.Compute` is called with a token that is already cancelled and texts that differ
- **THEN** it throws `OperationCanceledException`

### Requirement: Merge is built on change sets
`Merge.Compute` SHALL decide conflicts by the conflict rule of `ChangeSet.MapThrough` (change-set capability), with `BaseText` set to the base and `AdjacentEditsConflict` from `MergeOptions.AdjacentChangesConflict`, so that merge and the review Proposal's rebase follow one conflict rule. `MergeResult.Ours` and `MergeResult.Theirs` SHALL expose each side's change set over the base.

#### Scenario: Merge and MapThrough agree
- **WHEN** `Merge.Compute(b, ours, theirs)` is computed, and `result.Ours.MapThrough(result.Theirs)` is computed with `BaseText` `b` and the same adjacency option
- **THEN** an edit of ours is part of a `Conflict` region exactly when its mapping is `Conflict`, and part of a `Both` region exactly when its mapping is `AlreadyApplied`

