<!-- Generated from docs/CHANGE_SETS.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Change sets

A change set is a list of edits anchored to a base text: replace this range of the base with that text. Unlike a patch, an edit carries no context and is never matched fuzzily; it applies to the base it was made for. A change set can map positions and ranges of the base to the new text, be combined with the next change set, be undone, and be checked against another change set over the same base. [Three-way merge](MERGE.md) is built on it.

## Edits and change sets

A `TextEdit(Start, Length, NewText)` replaces `Length` characters of the base, from `Start`, with `NewText`. An edit with `Length` 0 is an insertion; one with an empty `NewText` is a deletion. Offsets and lengths count UTF-16 code units.

`ChangeSet.Create(baseLength, edits)` takes the edits in any order and puts them in canonical form:

- sorted by `Start`;
- edits that touch (one ends where the next starts) combined into one;
- edits that change nothing (length 0 and no new text) dropped.

It throws an `ArgumentException` for edits that overlap or fall outside the base. An insertion strictly inside another edit's range counts as overlapping. Insertions at the same offset are combined in the order given, and an insertion comes before a replacement that starts at the same offset. `Apply` applies the edits to the base:

```csharp
using Net.Code.DiffMatchPatch;

var changes = ChangeSet.Create(6, [new TextEdit(2, 1, "Y"), new TextEdit(1, 1, "X")]);

Console.WriteLine(changes.Edits.Length); // 1
Console.WriteLine(changes.Edits[0]); // TextEdit { Start = 1, Length = 2, NewText = XY, End = 3 }
Console.WriteLine(changes.Apply("abcdef")); // aXYdef
```

`BaseLength` is the length of the base and `NewLength` the length of the result. `Apply` throws an `ArgumentException` when the text's length is not `BaseLength`. `ChangeSet.Empty(baseLength)` is the change set with no edits.

Because touching edits are combined, two change sets with the same effect on the same base are equal. A change set has no identity: it is a value.

## From a diff

`DiffResult.ToChangeSet()` makes a change set over the diff's first text. Each run of deletions and insertions between two equalities becomes one edit:

```csharp
using Net.Code.DiffMatchPatch;

var characters = Diff.Compute("The cat sat.", "The cart sat.").ToChangeSet();
Console.WriteLine(characters.Edits[0]); // TextEdit { Start = 6, Length = 0, NewText = r, End = 6 }

var words = Diff.Compute("The cat sat.", "The cart sat.", new DiffOptions { Granularity = DiffGranularity.Word }).ToChangeSet();
Console.WriteLine(words.Edits[0]); // TextEdit { Start = 4, Length = 3, NewText = cart, End = 7 }
Console.WriteLine(words.Apply("The cat sat.")); // The cart sat.
```

## Map positions

`MapPosition(position, association)` gives where a position of the base ends up in the new text. When text is inserted exactly at the position, `Association` says on which side of it the position ends up:

- `Association.Before`: the position sticks to the character before it, so the inserted text ends up after it.
- `Association.After`: the position sticks to the character after it, so the inserted text ends up before it.

A position at the start or end of an edit's range, or inside it, maps to the start of the edit's new text with `Before` and to its end with `After`. `MappedPosition.IsDeleted` is `true` only for a position strictly inside a replaced or deleted range.

```csharp
using Net.Code.DiffMatchPatch;

var insertion = ChangeSet.Create(6, [new TextEdit(2, 0, "XY")]);
Console.WriteLine(insertion.MapPosition(2, Association.Before)); // MappedPosition { Position = 2, IsDeleted = False }
Console.WriteLine(insertion.MapPosition(2, Association.After)); // MappedPosition { Position = 4, IsDeleted = False }
Console.WriteLine(insertion.MapPosition(4, Association.Before)); // MappedPosition { Position = 6, IsDeleted = False }

var deletion = ChangeSet.Create(6, [new TextEdit(1, 3, "")]);
Console.WriteLine(deletion.MapPosition(2, Association.Before)); // MappedPosition { Position = 1, IsDeleted = True }
Console.WriteLine(deletion.MapPosition(4, Association.Before)); // MappedPosition { Position = 1, IsDeleted = False }
```

A position outside `[0, BaseLength]` throws an `ArgumentOutOfRangeException`.

## Map ranges

`MapRange(start, length)` maps a range of the base, such as a selection, a comment anchor or a section that a change may touch. The `MappedRange` gives the new `Start` and `Length`, and a `Kind`:

| Kind | Meaning |
|---|---|
| `Unchanged` | No edit overlaps, enters or touches the range. It may have moved. |
| `Touched` | An edit touches the range at its start or end without entering it. The range does not grow to include the edit's text. |
| `Modified` | An edit overlaps the range or lies inside it. The mapped range covers the new text of every such edit. |
| `Deleted` | The range lies entirely inside deleted text with no replacement. The mapped range is empty. |

```csharp
using Net.Code.DiffMatchPatch;

// "The cat sat on the mat." with "black " inserted before "cat".
var changes = ChangeSet.Create(23, [new TextEdit(4, 0, "black ")]);

Console.WriteLine(changes.MapRange(19, 3)); // MappedRange { Start = 25, Length = 3, Kind = Unchanged }
Console.WriteLine(changes.MapRange(4, 3)); // MappedRange { Start = 10, Length = 3, Kind = Touched }
Console.WriteLine(changes.MapRange(0, 7)); // MappedRange { Start = 0, Length = 13, Kind = Modified }
```

An empty range is mapped as a position, with the association given as the third argument (`Before` by default). It is `Touched` when text is inserted or replaced at its offset, and `Modified` when it lies strictly inside a replaced range.

`MapPosition` and `MapRange` use a binary search over the edits.

## Compose

`a.Compose(b)` gives the change set over `a`'s base that has the effect of applying `a` and then `b`. `b` must be a change set over `a`'s new text; otherwise `Compose` throws an `ArgumentException`. It does not need the base text: text that `b` changes inside `a`'s new text is taken from `a`'s edits.

```csharp
using Net.Code.DiffMatchPatch;

var first = ChangeSet.Create(3, [new TextEdit(1, 0, "XYZ")]);
var second = ChangeSet.Create(6, [new TextEdit(2, 1, "")]);
var both = first.Compose(second);

Console.WriteLine(both.Edits[0]); // TextEdit { Start = 1, Length = 0, NewText = XZ, End = 1 }
Console.WriteLine(both.Apply("abc") == second.Apply(first.Apply("abc"))); // True
```

For every base text `t`, `a.Compose(b).Apply(t)` equals `b.Apply(a.Apply(t))`.

Mapping a position through the composition gives the same result as mapping it through `a` and then through `b`, for positions that touch no edit of the composition. At an edit it can differ: composing merges the edits of both steps, so a position that `a` and `b` move step by step around their own edits lands somewhere between the composition's `Before` and `After` results.

## Invert

`Invert(baseText)` gives the change set over the new text that restores the base. It needs the base text, because the change set holds only the new text of each edit:

```csharp
using Net.Code.DiffMatchPatch;

var changes = ChangeSet.Create(6, [new TextEdit(1, 3, "Q")]);
var undo = changes.Invert("abcdef");

Console.WriteLine(undo.BaseLength); // 4
Console.WriteLine(undo.Edits[0]); // TextEdit { Start = 1, Length = 1, NewText = bcd, End = 2 }
Console.WriteLine(undo.Apply(changes.Apply("abcdef"))); // abcdef
```

## Map one change set through another

`a.MapThrough(b)` takes two change sets over the same base, for example two people's changes to the same document, and says, for each edit of `a`, what happens to it after `b` is applied. It returns one `EditMapping` per edit of `a`, in order, with an `Outcome`:

| Outcome | Meaning |
|---|---|
| `Mapped` | The edit does not conflict with `b`. `MappedEdit` is the same change over `b`'s new text. |
| `AlreadyApplied` | The edit conflicts only with edits of `b` that produce the same text: `b` already makes this change. |
| `Conflict` | The edit conflicts with edits of `b` that produce different text. `ConflictingEdits` lists them. |

```csharp
using Net.Code.DiffMatchPatch;

// Base "a\nb\nc\nd\n": ours changes "d", theirs changes "a".
var ours = ChangeSet.Create(8, [new TextEdit(6, 1, "D")]);
var theirs = ChangeSet.Create(8, [new TextEdit(0, 1, "AA")]);
var mapping = ours.MapThrough(theirs)[0];
Console.WriteLine($"{mapping.Outcome} {mapping.MappedEdit}"); // Mapped TextEdit { Start = 7, Length = 1, NewText = D, End = 8 }

// Both change "b", differently.
var b1 = ChangeSet.Create(6, [new TextEdit(2, 1, "B1")]);
var b2 = ChangeSet.Create(6, [new TextEdit(2, 1, "B2")]);
var conflict = b1.MapThrough(b2)[0];
Console.WriteLine($"{conflict.Outcome} {conflict.ConflictingEdits[0]}"); // Conflict TextEdit { Start = 2, Length = 1, NewText = B2, End = 3 }
```

Two edits conflict when their ranges overlap, when one is an insertion strictly inside the other's range, or when both are insertions at the same offset. Edits that only touch conflict when `MapThroughOptions.AdjacentEditsConflict` is `true`, the default. Edits of both sets that conflict, directly or through a chain, form a group.

Whether a group produces the same text on both sides depends on the base text around the edits. Pass it as `MapThroughOptions.BaseText` to have it compared. Without it, only a group of one edit on each side with equal edits counts as the same:

```csharp
using Net.Code.DiffMatchPatch;

var baseText = "The Buyer shall pay within 30 days.";
var ours = ChangeSet.Create(35, [new TextEdit(27, 2, "35")]);   // "30" -> "35"
var theirs = ChangeSet.Create(35, [new TextEdit(28, 1, "5")]);  // "0" -> "5"

Console.WriteLine(ours.MapThrough(theirs)[0].Outcome); // Conflict
Console.WriteLine(ours.MapThrough(theirs, new MapThroughOptions { BaseText = baseText })[0].Outcome); // AlreadyApplied
```

`MapThroughOptions` has three options:

| Option | Default | Meaning |
|---|---|---|
| `BaseText` | `null` | The base text, to decide whether a group produces the same text. |
| `AdjacentEditsConflict` | `true` | Whether edits that only touch conflict. Two insertions at the same offset always conflict. |
| `InsertionAssociation` | `Before` | The association a mapped insertion's offset is mapped with, which decides on which side of text that `b` inserts at the same place it ends up. |

A mapped edit with a range has its start mapped with `After` and its end with `Before`, so text that `b` inserts at its boundaries stays outside it. `MapThrough` throws an `ArgumentException` when the base lengths differ, or when `BaseText` does not have the base length.

`MapThrough` works in one pass over both edit lists, as does `Compose`. [Three-way merge](MERGE.md) uses the same conflict rule.

## Immutable values

`ChangeSet`, `TextEdit`, `MappedPosition`, `MappedRange` and `EditMapping` are immutable, have value equality, and can be shared between threads.
