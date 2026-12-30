<!-- Generated from docs/MERGE.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Merging texts

A three-way merge combines two texts that were both made from a common base: yours and someone else's. `Merge.Compute` finds what each side changed, keeps the changes that do not clash, and reports the ones that do as conflicts. It never chooses a side for you.

## Merge two texts

`Merge.Compute(baseText, ours, theirs)` returns a `MergeResult`. When there are no conflicts, `TryGetText` gives the merged text:

```csharp
using Net.Code.DiffMatchPatch;

var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");

Console.WriteLine(result.HasConflicts); // False
if (result.TryGetText(out var merged))
{
    Console.WriteLine(merged.Replace("\n", " ")); // A b c D
}
```

## Regions

`MergeResult.Regions` divides the base text into regions, in order. Their `BaseText` values together give the base text. Each `MergeRegion` has a `Kind`:

| Kind | Meaning |
|---|---|
| `Unchanged` | Neither side changed this part of the base. |
| `Ours` | Only ours changed it. |
| `Theirs` | Only theirs changed it. |
| `Both` | Both sides changed it, to the same text. |
| `Conflict` | Both sides changed it, to different texts. |

and the texts and positions on each side:

| Property | Meaning |
|---|---|
| `BaseStart`, `BaseLength`, `BaseText` | The region in the base text. `BaseLength` is 0 for an insertion. |
| `OursText`, `OursStart` | What ours made of the region, and where that is in ours. `OursText` is `BaseText` when ours did not change it. |
| `TheirsText`, `TheirsStart` | The same for theirs. |

Adjacent regions of the same kind are combined, except conflicts. All positions are 0-based UTF-16 offsets.

```csharp
using Net.Code.DiffMatchPatch;

var result = Merge.Compute("a\nb\nc\nd\n", "A\nb\nc\nd\n", "a\nb\nc\nD\n");
foreach (var region in result.Regions)
{
    Console.WriteLine($"{region.Kind} at {region.BaseStart}: '{region.BaseText.Replace("\n", " ")}'");
}
// Ours at 0: 'a '
// Unchanged at 2: 'b c '
// Theirs at 6: 'd '
```

The merged text is, region by region, the base text for `Unchanged`, ours for `Ours` and `Both`, and theirs for `Theirs`.

## Conflicts

When both sides changed the same part of the base differently, the region is a `Conflict`. `HasConflicts` is `true`, `Conflicts` lists the conflict regions, and `TryGetText` returns `false`. Decide each conflict with `Resolve`, which calls your function once per conflict, in order, and uses the text it returns:

```csharp
using Net.Code.DiffMatchPatch;

var result = Merge.Compute("a\nb\nc\n", "a\nB1\nc\n", "a\nB2\nc\n");

Console.WriteLine(result.HasConflicts); // True
var conflict = result.Conflicts[0];
Console.WriteLine($"{conflict.BaseText.Trim()} -> {conflict.OursText.Trim()} or {conflict.TheirsText.Trim()}"); // b -> B1 or B2

var merged = result.Resolve(region => region.TheirsText);
Console.WriteLine(merged.Replace("\n", " ")); // a B2 c
```

The library writes no conflict markers. To get git-style markers, return them from `Resolve`:

```csharp fragment
var withMarkers = result.Resolve(r => $"<<<<<<< ours\n{r.OursText}=======\n{r.TheirsText}>>>>>>> theirs\n");
```

## Conflict rules

Each side is diffed from the base, and its changes become the edits of a [change set](CHANGE_SETS.md) over the base. An edit of ours and an edit of theirs conflict when:

- their base ranges overlap;
- one is an insertion strictly inside the other's range;
- both are insertions at the same offset; or
- they touch (one ends where the other starts, or one is an insertion at the start or end of the other), and `AdjacentChangesConflict` is `true`, the default.

Edits that conflict, directly or through a chain of conflicting edits, form one region over the union of their base ranges. The region is `Both` when the two sides give it the same text, so the same change made on both sides, or the same text inserted at the same place, is not a conflict. Otherwise it is a `Conflict`.

| Base | Ours | Theirs | Result |
|---|---|---|---|
| `a b c` | `a B c` | `a B c` | `Both`: merged text `a B c`. |
| `a b c` | `a B1 c` | `a B2 c` | `Conflict` on `b`. |
| `a b c` | `a c` | `a B c` | `Conflict` on `b`: a deletion against a change. |
| `a c` | `a b1 c` | `a b2 c` | `Conflict`: two different insertions at the same point. |
| `a b c d` | `a B c d` | `a b C d` | `Conflict` on `b c` by default; merged text `a B C d` with `AdjacentChangesConflict = false`. |

(One line per letter; spaces stand for line feeds.)

Adjacent changes conflict by default, as in git and diff3: a reviewer who changed one line should see that someone also changed the next.

These are the conflict rules of `ChangeSet.MapThrough`, which merge uses: an edit of ours is in a `Conflict` region when `MapThrough` reports it as a conflict, and in a `Both` region when it reports it as already applied.

## Options

`MergeOptions` has two options:

| Option | Default | Meaning |
|---|---|---|
| `Granularity` | `Line` | The unit in which both sides are compared with the base. Every region starts and ends on a token boundary of it. |
| `AdjacentChangesConflict` | `true` | Whether changes that only touch conflict. Two different insertions at the same offset always conflict. |

At `Line` granularity two changes to the same line conflict. At `Word` granularity, changes to different words of a line merge:

```csharp
using Net.Code.DiffMatchPatch;

var baseText = "The cat sat on the mat.";
var ours = "The black cat sat on the mat.";
var theirs = "The cat sat on the red mat.";

Console.WriteLine(Merge.Compute(baseText, ours, theirs).HasConflicts); // True

var words = Merge.Compute(baseText, ours, theirs, new MergeOptions { Granularity = DiffGranularity.Word });
Console.WriteLine(words.TryGetText(out var merged)); // True
Console.WriteLine(merged); // The black cat sat on the red mat.
```

At `Word` granularity, two changed words separated by a space do not touch, because the space between them is an unchanged token. At `Line` and `Word` granularity the diffs have no cleanup; at `Character` granularity they get the semantic cleanup, which removes coincidental one-character matches that would split one change into several and cause conflicts that are not real.

## Determinism

`Merge.Compute` diffs without a time limit, so its result depends only on its arguments. Swapping ours and theirs swaps the `Ours` and `Theirs` kinds, texts and positions of every region. Cancellation through the `CancellationToken` throws an `OperationCanceledException`; there is no partial result. Because there is no time limit, a large text at `Word` granularity can take long: see [Performance](https://co-creative.github.io/netdiff/PERFORMANCE.md#merge).

`MergeResult.Ours` and `MergeResult.Theirs` are the change sets of the two sides over the base. `MergeResult` and `MergeRegion` are immutable records with value equality, and can be shared between threads.
