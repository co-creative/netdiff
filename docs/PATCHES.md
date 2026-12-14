# Making and applying patches

A patch is a change to one place in a text, together with a few characters of the text around it. A list of patches turns one text into another, like a diff, but it does not contain the parts of the text that stay the same. That makes it small enough to store or send, and the context lets it be applied to a text that has changed since (see [Patching text that has changed](FUZZY_PATCHING.md)).

## Make patches

`Patch.Compute(text1, text2)` compares the texts, [cleans up](CLEANUP.md) the diff for both readability and efficiency, and returns the patches:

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
| `Patch.Compute(text1, diffs)` | You have the first text and the diffs. |

`Patch.Compute(text1, text2)` also takes a time limit in seconds (`diffTimeout`, see [Timeouts and cancellation](DIFFS.md#timeouts-and-cancellation)) and the cost of an edit (`diffEditCost`, see [OptimizeForMachineProcessing](CLEANUP.md#for-programs-optimizeformachineprocessing)). `Patch.Compute(text1, diffs)` takes `patchMargin`, the number of characters of context to keep around each change; the default is 4. Before adding that margin, a patch grows its context until it occurs only once in the text, or until the patch is 32 characters minus two margins long.

## Write and read patches as text

`ToText` writes a list of patches in the diff-match-patch patch format; `PatchList.Parse` reads it back. The format is described in [Text formats](FORMATS.md#patch-text).

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute("Hello world", "Hello, world!");
var text = patches.ToText();
var parsed = PatchList.Parse(text);

Console.WriteLine(parsed.SequenceEqual(patches)); // True
```

`Parse` throws an `ArgumentException` when a patch does not start with a valid `@@` header line, or when a line in a patch does not start with a space, `-` or `+`.

## Apply patches

`Apply` returns the patched text and, for each patch, whether it could be applied:

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute("Hello world", "Hello, world!");
var (text, applied) = patches.Apply("Hello world");

Console.WriteLine(text); // Hello, world!
Console.WriteLine(string.Join(", ", applied)); // True
```

A patch that cannot be applied is left out; the others are still applied. Check `applied` when it matters that every change made it.

## The Patch type

`Patch` is an immutable record. `Start1` and `Length1` give the position and length of the patched range in the first text, `Start2` and `Length2` in the second, and `Diffs` holds the context and the changes. Positions count from 0. Two patches are equal when all of these are equal, including the diffs. The lists returned by `Patch.Compute` and `Patch.FromDiffs` compare by their contents too.
