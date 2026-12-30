<!-- Generated from docs/CLEANUP.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Cleaning up diffs

`Diff.Compute` returns the shortest diff. On texts that have little in common, the shortest diff is full of coincidental matches: single letters that happen to be equal. It is correct, but hard to read and wasteful to store. A cleanup rewrites the diff into a longer one that is easier to use. Both cleanups return a new `DiffResult`; the input is not changed.

## For people: MakeHumanReadable

`MakeHumanReadable` removes equalities that are too short to mean anything, and moves the remaining edits to word and line boundaries where it can:

```csharp
using Net.Code.DiffMatchPatch;

var diffs = Diff.Compute("mouse", "sofas");
Console.WriteLine(string.Join(" ", diffs));
// Diff(Delete,"m") Diff(Insert,"s") Diff(Equal,"o") Diff(Delete,"u") Diff(Insert,"fa") Diff(Equal,"s") Diff(Delete,"e")

var readable = diffs.MakeHumanReadable();
Console.WriteLine(string.Join(" ", readable));
// Diff(Delete,"mouse") Diff(Insert,"sofas")
```

Use it before you show a diff to a person.

## For programs: OptimizeForMachineProcessing

Every edit has a cost for a program that stores, sends or applies it. `OptimizeForMachineProcessing` merges edits that are separated by short equalities when that makes the diff cheaper overall:

```csharp
using Net.Code.DiffMatchPatch;

Diff[] diffs = [Diff.Delete("ab"), Diff.Insert("12"), Diff.Equal("xyz"), Diff.Delete("cd"), Diff.Insert("34")];

Console.WriteLine(string.Join(" ", diffs.OptimizeForMachineProcessing()));
// Diff(Delete,"abxyzcd") Diff(Insert,"12xyz34")
```

`diffEditCost` sets the cost of one edit, counted in characters. The default is 4. An equality is merged into the edits around it when it is shorter than `diffEditCost` and has both a deletion and an insertion on each side, or when it is shorter than half of `diffEditCost` and has three of those four. Raise it to get fewer, larger edits:

```csharp
using Net.Code.DiffMatchPatch;

Diff[] diffs = [Diff.Delete("ab"), Diff.Insert("12"), Diff.Equal("wxyz"), Diff.Delete("cd"), Diff.Insert("34")];

Console.WriteLine(diffs.OptimizeForMachineProcessing().Count); // 5
Console.WriteLine(diffs.OptimizeForMachineProcessing(diffEditCost: 5).Count); // 2
```

[`Patch.Compute`](PATCHES.md) runs both cleanups for you before it makes patches.

## Cleanups and granularity

Both cleanups work on characters. On a [word or line diff](DIFFS.md#granularity) they can move an edit off a word or line boundary. To clean up such a diff on its words or lines, set `DiffOptions.Cleanup` to `Semantic` or `Efficiency` when you compute it; see [Cleanup at word and line granularity](DIFFS.md#cleanup-at-word-and-line-granularity).
