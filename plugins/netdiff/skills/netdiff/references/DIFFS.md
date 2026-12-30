<!-- Generated from docs/DIFFS.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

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

Two `DiffResult` values are equal when they hold equal diffs in the same order. Every method that returns diffs returns a `DiffResult`: `Diff.Compute`, `MakeHumanReadable`, `OptimizeForMachineProcessing` and `DiffList.FromDelta`. To make one from diffs you have, use `DiffResult.Create(diffs)`.

## Options

`Diff.Compute` takes a `DiffOptions` record. Every property has a default, so set only what you need:

| Option | Default | Meaning |
|---|---|---|
| `Granularity` | `Character` | Compare characters, words or lines. See [Granularity](#granularity). |
| `Cleanup` | `None` | Run a cleanup on the result: `None`, `Semantic` or `Efficiency`. See [Cleanup at word and line granularity](#cleanup-at-word-and-line-granularity). |
| `EditCost` | 4 | The cost of an edit for the `Efficiency` cleanup. |
| `LineSpeedup` | `true` | For `Character` granularity: compare the lines first. See [Line speed-up](#line-speed-up). |
| `Timeout` | `null` | The time to spend looking for the shortest diff; `null` for no limit. See [Timeouts and cancellation](#timeouts-and-cancellation). |

With the defaults, `Diff.Compute` gives the same result as 1.0.

## Get the texts back

`Text1()` and `Text2()` rebuild the first and the second text from any sequence of diffs:

```csharp
using Net.Code.DiffMatchPatch;

var diffs = Diff.Compute("Good morning", "Good evening");

Console.WriteLine(diffs.Text1()); // Good morning
Console.WriteLine(diffs.Text2()); // Good evening
```

This holds at every granularity: the diff texts concatenate back to the inputs, character for character.

## The Diff type

`Diff` is a `readonly record struct`, so two diffs with the same operation and text are equal. Create one with a factory method or the constructor:

```csharp
using Net.Code.DiffMatchPatch;

Diff[] diffs = [Diff.Equal("Good "), Diff.Delete("morning"), Diff.Insert("evening")];

Console.WriteLine(diffs[1] == new Diff(Operation.Delete, "morning")); // True
Console.WriteLine(diffs[1]); // Diff(Delete,"morning")
Console.WriteLine(diffs.Text2()); // Good evening
```

Every method that takes diffs accepts any `IEnumerable<Diff>`, so diffs you build or store yourself work the same as a `DiffResult`. `default(Diff)` has an empty `Text`.

## Granularity

`DiffOptions.Granularity` sets the unit in which the texts are compared:

| Granularity | Unit | Use it for |
|---|---|---|
| `Character` | One character. The default, and the original diff-match-patch's `diff_main`. | Short texts, and diffs that a program processes. |
| `Word` | A word, a punctuation mark, a run of white space or a line break. | Text that people read: documents, contracts, messages. |
| `Line` | A line. | Code, configuration and other line-based files. |

At `Word` and `Line` granularity every diff starts and ends on a token boundary, so a diff never splits a word or a line:

```csharp
using Net.Code.DiffMatchPatch;

var characters = Diff.Compute("The cat sat.", "The cart sat.");
Console.WriteLine(string.Join(" ", characters));
// Diff(Equal,"The ca") Diff(Insert,"r") Diff(Equal,"t sat.")

var words = Diff.Compute("The cat sat.", "The cart sat.", new DiffOptions { Granularity = DiffGranularity.Word });
Console.WriteLine(string.Join(" ", words));
// Diff(Equal,"The ") Diff(Delete,"cat") Diff(Insert,"cart") Diff(Equal," sat.")

var lines = Diff.Compute("alpha\nbeta\ngamma\n", "alpha\nbeta2\ngamma\n", new DiffOptions { Granularity = DiffGranularity.Line });
Console.WriteLine(string.Join(" ", lines));
// Diff(Equal,"alpha¶") Diff(Delete,"beta¶") Diff(Insert,"beta2¶") Diff(Equal,"gamma¶")
```

`Diff.ToString()` shows a line feed as `¶`.

### Line tokens

A line runs up to and including its line feed (`\n`). The text after the last line feed, if any, is the last line. A carriage return (`\r`) is an ordinary character of its line, so a line whose ending changed from `\r\n` to `\n` is a changed line. These are the lines of the original's `diff_linesToChars`.

### Word tokens

Word tokens are read per Unicode code point (a surrogate pair is one code point), using the general category that `CharUnicodeInfo` reports. A token is one of:

1. A run of letters, marks, numbers and connector punctuation (such as `_`). Accented letters written with combining marks stay inside their word.
2. A single ideograph or kana character (CJK ideographs, hiragana, katakana and related ranges). Chinese and Japanese are written without spaces, so each character is a token of its own.
3. A line break: `\r\n`, `\n` or `\r`.
4. A run of other white space: spaces, tabs, `\v` and `\f`.
5. Any other single code point: a punctuation mark, a symbol, an emoji.

```csharp
using Net.Code.DiffMatchPatch;

var options = new DiffOptions { Granularity = DiffGranularity.Word };

Console.WriteLine(string.Join(" ", Diff.Compute("Hello, world!", "Hello world!", options)));
// Diff(Equal,"Hello") Diff(Delete,",") Diff(Equal," world!")

Console.WriteLine(string.Join(" ", Diff.Compute("我爱猫", "我爱狗", options)));
// Diff(Equal,"我爱") Diff(Delete,"猫") Diff(Insert,"狗")
```

These rules are not full Unicode word segmentation (UAX #29), which would need data tables the package does not have. What that means in practice:

- `don't` is three tokens (`don`, `'`, `t`), and so is `3.14`.
- An emoji sequence joined with zero-width joiners is split into its code points.
- Thai, Lao, Khmer and Burmese are written without spaces between words, so a whole phrase is one token.
- Categories come from the Unicode data of the .NET runtime. A character that a newer Unicode version assigns may give different tokens on an older runtime.

### Token limit

A word or line diff encodes each distinct token as one `char`, as the original's line mode does. That allows 43,690 distinct tokens in the first text and 65,535 in both texts together. Past that limit, the rest of the text becomes one token. The result is still a correct diff, and its boundaries still fall on token boundaries, but it is coarse in that part of the text: a change after the limit can show as a deletion and an insertion of the rest of the text. Word diffs reach the limit in texts with tens of thousands of distinct words.

### Cleanup at word and line granularity

`DiffOptions.Cleanup` runs a cleanup before the tokens are turned back into text, so the result keeps its token boundaries:

- `Semantic` removes short equalities between edits, as [`MakeHumanReadable`](CLEANUP.md) does. At word and line granularity it does not shift edits to word boundaries: they are on token boundaries already.
- `Efficiency` merges edits separated by short equalities, as [`OptimizeForMachineProcessing`](CLEANUP.md#for-programs-optimizeformachineprocessing) does. `EditCost` counts tokens at word and line granularity, characters at character granularity.

`MakeHumanReadable` and `OptimizeForMachineProcessing` work on characters. Called on a word or line diff, they can move edits off word or line boundaries; use `DiffOptions.Cleanup` instead.

```csharp
using Net.Code.DiffMatchPatch;

var options = new DiffOptions { Granularity = DiffGranularity.Word, Cleanup = DiffCleanup.Semantic };
var diffs = Diff.Compute("The quick brown fox", "The slow brown dog", options);
Console.WriteLine(string.Join(" ", diffs));
// Diff(Equal,"The ") Diff(Delete,"quick") Diff(Insert,"slow") Diff(Equal," brown ") Diff(Delete,"fox") Diff(Insert,"dog")
```

## Line speed-up

At `Character` granularity, on longer texts, `Compute` first compares the texts line by line, then compares the changed lines character by character. This is much faster on texts with many lines. The result is still correct, but it can be slightly longer than the shortest diff.

The speed-up is used when both texts are longer than 100 characters. Turn it off with `LineSpeedup = false`:

```csharp fragment
var diffs = Diff.Compute(text1, text2, new DiffOptions { LineSpeedup = false });
```

The speed-up is not the same as `Line` granularity. `Line` granularity compares whole lines and stops there; the speed-up goes on to compare the changed lines character by character. `LineSpeedup` has no effect at `Word` and `Line` granularity.

## Timeouts and cancellation

Finding the shortest diff can take a long time on large texts that have little in common. Set `Timeout` to put a bound on it:

```csharp fragment
var diffs = Diff.Compute(text1, text2, new DiffOptions { Timeout = TimeSpan.FromSeconds(0.5) });
```

With a time limit, `Compute` also splits the texts on a long common substring when it finds one, which is faster but can give a longer diff. When the time is up, it stops looking for the shortest diff and returns the rest as one deletion and one insertion. The result is always a correct diff: `Text1()` and `Text2()` still give the two texts. The limit applies at every granularity. A `Timeout` of zero or less throws an `ArgumentOutOfRangeException`.

To stop from your own code, pass a `CancellationToken`. Cancellation throws an `OperationCanceledException`; it never returns a partial diff:

```csharp
using Net.Code.DiffMatchPatch;

var text1 = "The quick brown fox jumps over the lazy dog.";
var text2 = "The quick red fox jumped over the lazy cat.";

using var cancellation = new CancellationTokenSource();
cancellation.Cancel();

try
{
    Diff.Compute(text1, text2, cancellationToken: cancellation.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Cancelled"); // Cancelled
}
```

Use `Timeout` when a coarser diff is acceptable, and the token when the caller no longer needs the result. In 1.0 the token was the time limit: cancelling it returned a diff. In 2.0 it throws.
