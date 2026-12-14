# Computing diffs

A diff is the list of pieces that turns one text into another. Each piece is a `Diff`: an `Operation` and the text it applies to.

| Operation | Meaning |
|---|---|
| `Operation.Equal` | The text is in both versions. |
| `Operation.Delete` | The text is only in the first version. |
| `Operation.Insert` | The text is only in the second version. |

Read the pieces in order. Equal and deleted pieces together give the first text; equal and inserted pieces together give the second.

## Compute a diff

`Diff.Compute(text1, text2)` returns a `DiffResult`, an immutable `IReadOnlyList<Diff>`:

```csharp
using Net.Code.DiffMatchPatch;

var diffs = Diff.Compute("kitten", "sitting");

Console.WriteLine(diffs.Count); // 7
foreach (var diff in diffs)
{
    Console.WriteLine($"{diff.Operation} {diff.Text}");
}
// Delete k
// Insert s
// Equal itt
// Delete e
// Insert i
// Equal n
// Insert g
```

The result is the shortest diff: it keeps as many characters equal as possible. That makes it exact, but not always easy to read. [Cleaning up diffs](CLEANUP.md) explains how to make it readable.

## Get the texts back

`Text1()` and `Text2()` rebuild the first and the second text from any sequence of diffs:

```csharp
using Net.Code.DiffMatchPatch;

var diffs = Diff.Compute("Good morning", "Good evening");

Console.WriteLine(diffs.Text1()); // Good morning
Console.WriteLine(diffs.Text2()); // Good evening
```

## The Diff type

`Diff` is a `readonly record struct`, so two diffs with the same operation and text are equal. Create one with a factory method or the constructor:

```csharp
using Net.Code.DiffMatchPatch;

Diff[] diffs = [Diff.Equal("Good "), Diff.Delete("morning"), Diff.Insert("evening")];

Console.WriteLine(diffs[1] == new Diff(Operation.Delete, "morning")); // True
Console.WriteLine(diffs[1]); // Diff(Delete,"morning")
Console.WriteLine(diffs.Text2()); // Good evening
```

Every method that takes diffs accepts any `IEnumerable<Diff>`, so diffs you build or store yourself work the same as a `DiffResult`.

## Line mode

On longer texts, `Compute` first compares the texts line by line, then compares the changed lines character by character. This is much faster on texts with many lines. The result is still correct, but it can be slightly longer than the shortest diff.

Line mode is used when both texts are longer than 100 characters. Turn it off with `checklines: false`:

```csharp fragment
var diffs = Diff.Compute(text1, text2, checklines: false);
```

## Timeouts and cancellation

Finding the shortest diff can take a long time on large texts that have little in common. Give `Compute` a time limit in seconds to put a bound on it:

```csharp fragment
var diffs = Diff.Compute(text1, text2, timeoutInSeconds: 0.5f);
```

With a time limit, `Compute` also splits the texts on a long common substring when it finds one, which is faster but can give a longer diff. When the time is up, it stops looking for the shortest diff and returns the rest as one deletion and one insertion. The result is always a correct diff: `Text1()` and `Text2()` still give the two texts.

To stop from your own code, pass a `CancellationToken`. Cancellation does not throw; it ends the search in the same way as a time limit:

```csharp
using Net.Code.DiffMatchPatch;

var text1 = "The quick brown fox jumps over the lazy dog.";
var text2 = "The quick red fox jumped over the lazy cat.";

using var cancellation = new CancellationTokenSource();
cancellation.Cancel();

var diffs = Diff.Compute(text1, text2, checkLines: false, optimizeForSpeed: false, cancellation.Token);

Console.WriteLine(diffs.Text1() == text1); // True
Console.WriteLine(diffs.Text2() == text2); // True
```

`optimizeForSpeed: true` turns on the common-substring split, as a time limit does.
