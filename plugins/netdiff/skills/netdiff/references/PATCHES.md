<!-- Generated from docs/PATCHES.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Making and applying patches

A patch is a change to one place in a text, together with a few characters of the text around it. A list of patches turns one text into another, like a diff, but it does not contain the parts of the text that stay the same. That makes it small enough to store or send, and the context lets it be applied to a text that has changed since (see [Patching text that has changed](FUZZY_PATCHING.md)).

## Make patches

`Patch.Compute(text1, text2)` compares the texts, [cleans up](CLEANUP.md) the diff for both readability and efficiency, and returns the patches as a `PatchList`:

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute(
    "The quick brown fox jumps over the lazy dog.",
    "The quick red fox jumps over the lazy dog.");

Console.WriteLine(patches.Count); // 1
Console.Write(patches[0]);
// @@ -7,13 +7,11 @@
// ick
// -brown
// +red
// fox
```

The other ways to make patches start from diffs you already have:

| Method | Use it when |
|---|---|
| `Patch.Compute(text1, text2)` | You have both texts. |
| `Patch.FromDiffs(diffs)` | You have the diffs; the first text is rebuilt from them. |
| `Patch.FromDiffs(text1, diffs)` | You have the first text and the diffs. |

`Patch.Compute` takes a `PatchOptions` record:

| Option | Default | Meaning |
|---|---|---|
| `Timeout` | `null` | The time limit for the diff; `null` for no limit. See [Timeouts and cancellation](DIFFS.md#timeouts-and-cancellation). |
| `EditCost` | 4 | The cost of an edit, in characters, for the efficiency cleanup. See [OptimizeForMachineProcessing](CLEANUP.md#for-programs-optimizeformachineprocessing). |
| `Margin` | 4 | The number of characters of context to keep around each change. |

`Patch.FromDiffs(text1, diffs, patchMargin)` takes the margin as an argument; the default is 4. Before adding that margin, a patch grows its context until it occurs only once in the text, or until the patch is 32 characters minus two margins long. With a margin of 0, patches have no context.

`Patch.Compute` diffs at character granularity. For patches whose changes are whole words, make a [word diff](DIFFS.md#granularity) and pass it to `Patch.FromDiffs(text1, diffs)`.

`Patch.Compute` also takes a `CancellationToken`. Cancellation throws an `OperationCanceledException`.

## Write and read patches as text

`ToText` writes a list of patches in the diff-match-patch patch format; `PatchList.Parse` reads it back. The format is described in [Text formats](FORMATS.md#patch-text).

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute("Hello world", "Hello, world!");
var text = patches.ToText();
var parsed = PatchList.Parse(text);

Console.WriteLine(parsed == patches); // True
```

`Parse` throws an `ArgumentException` when a patch does not start with a valid `@@` header line, or when a line in a patch does not start with a space, `-` or `+`.

## Apply patches

`Apply` returns a `PatchApplyResult`: the patched text and one outcome per patch.

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute("Hello world", "Hello, world!");
var result = patches.Apply("Hello world");

Console.WriteLine(result.Text); // Hello, world!
Console.WriteLine(result.AllApplied); // True
Console.WriteLine(result.Patches[0].Status); // Exact
```

A patch that cannot be applied is left out; the others are still applied. Check `AllApplied` when it matters that every change made it, and the outcomes in `Patches` to find out which patch failed, where each one applied and how closely its context matched. [Patching text that has changed](FUZZY_PATCHING.md) describes the outcomes.

## The Patch and PatchList types

`Patch` is an immutable, sealed record. `Start1` and `Length1` give the position and length of the patched range in the first text, `Start2` and `Length2` in the second, and `Diffs`, an `ImmutableArray<Diff>`, holds the context and the changes. Positions count from 0. Two patches are equal when all of these are equal, including the diffs.

`PatchList` is an immutable `IReadOnlyList<Patch>`. Two lists are equal when they hold equal patches in the same order. `PatchList.Empty` is the empty list; `PatchList.Create(patches)` makes a list from patches you have.
