# change-set Specification

## Purpose
TBD - created by archiving change v2-review-foundations. Update Purpose after archive.
## Requirements
### Requirement: A change set is a canonical list of edits over a base
`ChangeSet` SHALL be an immutable, sealed type with `BaseLength`, `NewLength` and `Edits`, an `ImmutableArray<TextEdit>`. `TextEdit` SHALL be an immutable record of `Start` and `Length` (a range of the base, in UTF-16 code units) and `NewText` (its replacement). The edits of a change set SHALL be in canonical form: ordered by `Start`, within the base, not overlapping, not touching (between two edits there is at least one unchanged base character), and with no edit that changes nothing (`Length` 0 and `NewText` empty, or `NewText` equal to the base text it replaces, which cannot be checked without the base and is therefore removed only by `DiffResult.ToChangeSet`). `ChangeSet.Create(int baseLength, IEnumerable<TextEdit> edits)` SHALL sort the edits, combine edits that touch into one edit, drop empty edits, and throw `ArgumentException` for edits that overlap or fall outside the base. `ChangeSet.Empty(int baseLength)` SHALL return the change set with no edits. Two change sets SHALL be equal when their base lengths and edits are equal.

#### Scenario: Overlapping edits are rejected
- **WHEN** `ChangeSet.Create(6, [new TextEdit(1, 3, "X"), new TextEdit(2, 1, "Y")])` is called
- **THEN** it throws `ArgumentException`

#### Scenario: Touching edits are combined
- **WHEN** `ChangeSet.Create(6, [new TextEdit(2, 1, "Y"), new TextEdit(1, 1, "X")])` is called
- **THEN** `Edits` is one edit with `Start` 1, `Length` 2 and `NewText` `"XY"`, and `NewLength` is 6

#### Scenario: An edit outside the base is rejected
- **WHEN** `ChangeSet.Create(6, [new TextEdit(5, 2, "X")])` is called
- **THEN** it throws `ArgumentException`

### Requirement: Diffs convert to change sets
`DiffResult.ToChangeSet()` SHALL return the change set whose edits are the changes of the diff: each run of deletions and insertions between two equalities becomes one edit over the diff's source text. It SHALL replace the 1.0 diff-to-edit conversions; there is no separate `ToEdits()`.

#### Scenario: An insertion
- **WHEN** `Diff.Compute("The cat sat.", "The cart sat.").ToChangeSet()` is called
- **THEN** `BaseLength` is 12, `NewLength` is 13, and `Edits` is one edit with `Start` 6, `Length` 0 and `NewText` `"r"`

#### Scenario: A word replacement
- **WHEN** `Diff.Compute("The cat sat.", "The cart sat.", new DiffOptions { Granularity = DiffGranularity.Word }).ToChangeSet()` is called
- **THEN** `Edits` is one edit with `Start` 4, `Length` 3 and `NewText` `"cart"`

#### Scenario: Round trip
- **WHEN** `Diff.Compute(text1, text2).ToChangeSet().Apply(text1)` is called for any two texts, at every granularity
- **THEN** it returns `text2`

### Requirement: Applying a change set
`ChangeSet.Apply(string baseText)` SHALL return the base with every edit applied, building the result once. It SHALL throw `ArgumentException` when `baseText.Length` is not `BaseLength`.

#### Scenario: Apply
- **WHEN** `ChangeSet.Create(6, [new TextEdit(0, 1, "A"), new TextEdit(5, 1, "F")]).Apply("abcdef")` is called
- **THEN** it returns `"AbcdeF"`

#### Scenario: Wrong base length
- **WHEN** a change set with `BaseLength` 6 is applied to `"abc"`
- **THEN** it throws `ArgumentException`

### Requirement: Mapping positions through a change set
`ChangeSet.MapPosition(int position, Association association)` SHALL return a `MappedPosition` with `Position`, the corresponding offset in the new text, and `IsDeleted`, `true` when the position lay strictly inside a replaced or deleted range. `Association` SHALL be `Before` or `After`: a position associated `Before` is attached to the character before it, so text inserted at the position ends up after it; a position associated `After` is attached to the character after it, so inserted text ends up before it. A position strictly inside a replaced range SHALL map to the start of the replacement for `Before` and to its end for `After`. Positions SHALL be in `[0, BaseLength]`; others SHALL throw `ArgumentOutOfRangeException`.

#### Scenario: Insertion at the position
- **WHEN** `ChangeSet.Create(6, [new TextEdit(2, 0, "XY")])` maps position 2
- **THEN** with `Before` the result is 2, with `After` it is 4, and `IsDeleted` is `false` for both

#### Scenario: Position after an insertion
- **WHEN** the same change set maps position 4 with `Before`
- **THEN** the result is 6

#### Scenario: Position inside a deletion
- **WHEN** `ChangeSet.Create(6, [new TextEdit(1, 3, "")])` maps position 2 with `Before`
- **THEN** the result is 1 with `IsDeleted` `true`

#### Scenario: Position at the end of a deletion
- **WHEN** the same change set maps position 4
- **THEN** the result is 1 with `IsDeleted` `false`

### Requirement: Mapping ranges through a change set
`ChangeSet.MapRange(int start, int length, Association emptyRangeAssociation = Association.Before)` SHALL return a `MappedRange` with the new `Start` and `Length` and a `Kind`:
- `Unchanged`: no edit overlaps, enters or touches the range; it may have moved;
- `Touched`: an edit touches the range at its start or end without entering it (an edit ending at `start`, an edit starting at `start + length`, or, for an empty range, an insertion at the same offset); the range does not grow to include the edit's text;
- `Modified`: an edit overlaps the range or lies strictly inside it; the mapped range covers the replacement text of every such edit;
- `Deleted`: the range is non-empty and lies entirely inside deleted text with no replacement; the mapped range is empty.

An empty range strictly inside a replaced range SHALL be `Modified`. An empty range SHALL map its position with `emptyRangeAssociation`.

#### Scenario: A range that moves
- **WHEN** `ChangeSet.Create(23, [new TextEdit(4, 0, "black ")])`, a change set over `"The cat sat on the mat."`, maps the range of `"mat"` (start 19, length 3)
- **THEN** the result is `Unchanged` with `Start` 25 and `Length` 3

#### Scenario: An insertion at the start of a range
- **WHEN** the same change set maps the range of `"cat"` (start 4, length 3)
- **THEN** the result is `Touched` with `Start` 10 and `Length` 3

#### Scenario: An insertion inside a range
- **WHEN** the same change set maps the range of `"The cat"` (start 0, length 7)
- **THEN** the result is `Modified` with `Start` 0 and `Length` 13

#### Scenario: A deleted range
- **WHEN** `ChangeSet.Create(23, [new TextEdit(4, 4, "")])` maps the range of `"cat"` (start 4, length 3)
- **THEN** the result is `Deleted` with `Start` 4 and `Length` 0

### Requirement: Composing change sets
`ChangeSet.Compose(ChangeSet next)` SHALL return the change set over this set's base that has the effect of applying this set and then `next`. It SHALL throw `ArgumentException` when `next.BaseLength` is not this set's `NewLength`. It SHALL not need the base text: text that `next` changes inside this set's insertions is taken from this set's `NewText`.

#### Scenario: Edits in different places
- **WHEN** `ChangeSet.Create(6, [new TextEdit(0, 1, "A")]).Compose(ChangeSet.Create(6, [new TextEdit(5, 1, "F")]))` is called
- **THEN** the result has the edits `(0, 1, "A")` and `(5, 1, "F")`

#### Scenario: An edit inside an earlier insertion
- **WHEN** `ChangeSet.Create(3, [new TextEdit(1, 0, "XYZ")]).Compose(ChangeSet.Create(6, [new TextEdit(2, 1, "")]))` is called
- **THEN** the result is one edit `(1, 0, "XZ")`

#### Scenario: Composition law
- **WHEN** `a.Compose(b).Apply(t)` and `b.Apply(a.Apply(t))` are computed for change sets `a` over `t` and `b` over `a.Apply(t)`
- **THEN** they are equal

#### Scenario: Length mismatch
- **WHEN** a change set with `NewLength` 6 is composed with one with `BaseLength` 5
- **THEN** it throws `ArgumentException`

### Requirement: Inverting a change set
`ChangeSet.Invert(string baseText)` SHALL return the change set over the new text that restores `baseText`. It SHALL throw `ArgumentException` when `baseText.Length` is not `BaseLength`.

#### Scenario: Invert
- **WHEN** `ChangeSet.Create(6, [new TextEdit(1, 3, "Q")]).Invert("abcdef")` is called
- **THEN** the result has `BaseLength` 4 and one edit `(1, 1, "bcd")`, and applying it to `"aQef"` gives `"abcdef"`

### Requirement: Mapping one change set's edits through another
`ChangeSet.MapThrough(ChangeSet other, MapThroughOptions? options = null)` SHALL take two change sets over the same base and return one `EditMapping` per edit of this set, in order. `MapThroughOptions` SHALL have `BaseText` (optional), `AdjacentEditsConflict` (default `true`) and `InsertionAssociation` (default `Before`). Each mapping SHALL carry the `Edit`, an `Outcome` and, where it applies, the `MappedEdit` over `other`'s new text and the `ConflictingEdits` of `other`:
- `Mapped`: the edit does not conflict with any edit of `other`; `MappedEdit` is the same change at its new place;
- `AlreadyApplied`: the edit conflicts only with edits of `other` that produce the same text (below); there is no `MappedEdit`;
- `Conflict`: the edit conflicts with one or more edits of `other`, listed in `ConflictingEdits`, and they do not produce the same text.

Two edits SHALL conflict when their ranges overlap, when one is an insertion strictly inside the other's range, or when both are insertions at the same offset. Edits that only touch SHALL conflict when `AdjacentEditsConflict` is `true` and be mapped when it is `false`. Edits of both sets that conflict, directly or through a chain, form a group over the union of their ranges. The group *produces the same text* when applying this set's edits of the group and applying `other`'s edits of the group to that union give the same string. Deciding that needs the base text of the union outside the edits: when `BaseText` is given, the comparison SHALL be made on the text; when it is not, only groups of one edit on each side with equal `Start`, `Length` and `NewText` SHALL count as producing the same text. Every edit of this set in a group that produces the same text SHALL be `AlreadyApplied`.

When a mapped edit touches an edit of `other`, its new place SHALL follow association: a non-empty edit's start is mapped with `After` and its end with `Before`, so text `other` inserts at its boundary stays outside it; an insertion is mapped with `InsertionAssociation`. `ArgumentException` SHALL be thrown when the base lengths differ, or when `BaseText` is given and its length is not the base length. This is the primitive that three-way merge and the review Proposal's rebase are built on.

#### Scenario: An edit elsewhere is shifted
- **WHEN** `ChangeSet.Create(8, [new TextEdit(6, 1, "D")]).MapThrough(ChangeSet.Create(8, [new TextEdit(0, 1, "AA")]))` is called (base `"a\nb\nc\nd\n"`)
- **THEN** the one mapping is `Mapped` with `MappedEdit` `(7, 1, "D")`

#### Scenario: The same edit on both sides
- **WHEN** `ChangeSet.Create(8, [new TextEdit(6, 1, "D")]).MapThrough(ChangeSet.Create(8, [new TextEdit(6, 1, "D")]))` is called
- **THEN** the one mapping is `AlreadyApplied`

#### Scenario: Different edits of the same range
- **WHEN** `ChangeSet.Create(6, [new TextEdit(2, 1, "B1")]).MapThrough(ChangeSet.Create(6, [new TextEdit(2, 1, "B2")]))` is called (base `"a\nb\nc\n"`)
- **THEN** the one mapping is `Conflict` with `ConflictingEdits` `[(2, 1, "B2")]`

#### Scenario: Touching edits
- **WHEN** `ChangeSet.Create(6, [new TextEdit(2, 2, "B\n")])` is mapped through `ChangeSet.Create(6, [new TextEdit(4, 1, "C")])`
- **THEN** the mapping is `Conflict` by default, and `Mapped` with `MappedEdit` `(2, 2, "B\n")` when `AdjacentEditsConflict` is `false`

#### Scenario: The same result from different edits
- **WHEN** `ChangeSet.Create(35, [new TextEdit(27, 2, "35")])` is mapped through `ChangeSet.Create(35, [new TextEdit(28, 1, "5")])` (base `"The Buyer shall pay within 30 days."`)
- **THEN** the mapping is `AlreadyApplied` when `BaseText` is the base, and `Conflict` without it

#### Scenario: An insertion at the boundary of another edit
- **WHEN** `ChangeSet.Create(6, [new TextEdit(2, 0, "X")])` is mapped through `ChangeSet.Create(6, [new TextEdit(2, 2, "YY")])` with `AdjacentEditsConflict` `false`
- **THEN** the mapped edit is `(2, 0, "X")` with `InsertionAssociation` `Before`, and `(4, 0, "X")` with `After`

### Requirement: Change sets are immutable and cheap to share
`ChangeSet`, `TextEdit`, `MappedPosition`, `MappedRange` and `EditMapping` SHALL be immutable and safe to share between threads. `MapPosition` and `MapRange` SHALL run in O(log E) for E edits; `Compose`, `MapThrough` and `Apply` in O(E₁ + E₂) or O(E + n) for a text of length n.

#### Scenario: Shared between threads
- **WHEN** one change set is mapped, applied and composed from several threads at once
- **THEN** every call returns the same results as the same calls made on one thread

