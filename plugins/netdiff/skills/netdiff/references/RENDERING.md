<!-- Generated from docs/RENDERING.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Rendering diffs

`UnifiedDiff` is a model of a line diff that a UI can show without parsing anything: hunks of changed lines with context lines, line numbers on both sides, and the words that changed inside each line. The same model writes the unified diff text of GNU diff, for people, agents and tools.

## Create a unified diff

`UnifiedDiff.Create(oldText, newText)` compares the texts line by line and groups the changes into hunks:

```csharp
using Net.Code.DiffMatchPatch;

var diff = UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n");
var hunk = diff.Hunks[0];

Console.WriteLine($"-{hunk.OldStart},{hunk.OldCount} +{hunk.NewStart},{hunk.NewCount}"); // -1,3 +1,3
foreach (var line in hunk.Lines)
{
    Console.WriteLine($"{line.Kind} {line.OldLineNumber} {line.NewLineNumber} {line.Text}");
}
// Context 1 1 a
// Deleted 2  b
// Inserted  2 B
// Context 3 3 c
```

The lines are compared with a minimal line diff, as GNU diff does. A line runs up to and including its line feed. Two equal texts give no hunks.

`Create` has no time limit, so the same texts and options always give the same model. It takes a `CancellationToken`; cancellation throws an `OperationCanceledException`.

## Hunks and lines

A `DiffHunk` holds:

| Property | Meaning |
|---|---|
| `OldStart`, `OldCount` | The 1-based number of the hunk's first line in the old text, and its number of context and deleted lines. |
| `NewStart`, `NewCount` | The same for the new text: context and inserted lines. |
| `Lines` | The lines, in order. In each change, the deleted lines come before the inserted lines. |

When `OldCount` is 0, `OldStart` is the number of the old line the hunk's lines go before; likewise for `NewCount`.

A `DiffLine` holds:

| Property | Meaning |
|---|---|
| `Kind` | `Context`, `Deleted` or `Inserted`. |
| `OldLineNumber` | The 1-based line number in the old text; `null` for an inserted line. |
| `NewLineNumber` | The 1-based line number in the new text; `null` for a deleted line. |
| `Text` | The text of the line, without its line ending. |
| `LineEnding` | `"\r\n"`, `"\n"`, or `""` for a last line without a line feed. A carriage return not followed by a line feed is part of `Text`. |
| `Changes` | The ranges of `Text` that changed. See [Inline changes](#inline-changes). |

## Context lines

`UnifiedDiffOptions.ContextLines` sets how many unchanged lines are shown before and after each change. The default is 3, as in `diff -u`. Two changes share a hunk when at most twice that many unchanged lines lie between them:

```csharp
using Net.Code.DiffMatchPatch;

var oldText = "1\n2\n3\n4\n5\n6\n7\n8\n9\n10\n";
var newText = "1\ntwo\n3\n4\n5\n6\n7\n8\nnine\n10\n";

foreach (var contextLines in new[] { 1, 3 })
{
    var diff = UnifiedDiff.Create(oldText, newText, new UnifiedDiffOptions { ContextLines = contextLines });
    Console.WriteLine($"{contextLines}: {string.Join(" ", diff.Hunks.Select(h => $"-{h.OldStart},{h.OldCount}"))}");
}
// 1: -1,3 -8,3
// 3: -1,10
```

A negative `ContextLines` throws an `ArgumentOutOfRangeException`.

## Inline changes

For each block of deleted lines followed by inserted lines, `Create` diffs the deleted lines against the inserted lines as a whole, with the [semantic cleanup](CLEANUP.md), and records on each line the ranges that changed. `DiffLine.Changes` is a list of `InlineChange(Start, Length)` ranges of the line's `Text`: the text deleted from a deleted line, or inserted into an inserted line. A range never includes the line ending.

`UnifiedDiffOptions.InlineGranularity` sets the unit of that diff:

| Value | Meaning |
|---|---|
| `DiffGranularity.Word` | Whole [words](DIFFS.md#word-tokens). The default. |
| `DiffGranularity.Character` | Characters. |
| `null` | No inline changes; `Changes` is empty. |

`DiffGranularity.Line` is not allowed, because it would mark whole lines; it throws an `ArgumentOutOfRangeException`.

```csharp
using Net.Code.DiffMatchPatch;

foreach (var granularity in new DiffGranularity?[] { DiffGranularity.Word, DiffGranularity.Character })
{
    var diff = UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n", new UnifiedDiffOptions { InlineGranularity = granularity });
    foreach (var line in diff.Hunks[0].Lines)
    {
        var changes = line.Changes.Select(c => $"'{line.Text.Substring(c.Start, c.Length)}' at {c.Start}");
        Console.WriteLine($"{granularity} {line.Kind}: {string.Join(", ", changes)}");
    }
}
// Word Deleted: 'cat' at 4
// Word Inserted: 'cart' at 4
// Character Deleted:
// Character Inserted: 'r' at 6
```

Because whole blocks are compared, a line that was split in two, or two lines that were joined, still get inline changes. A block of deleted lines with no inserted lines after it, or the other way round, has no inline changes, and neither do context lines.

The inline diff runs over the whole changed block. When a large file is rewritten completely, it is one large diff; see [Performance](https://co-creative.github.io/netdiff/PERFORMANCE.md#rendering) for what that costs, and pass a `CancellationToken` or set `InlineGranularity` to `null` when that matters.

## Unified diff text

`ToText()` writes the hunks in the unified format of GNU diff; `ToText(oldName, newName)` writes the `---` and `+++` lines first:

```csharp
using Net.Code.DiffMatchPatch;

Console.Write(UnifiedDiff.Create("a\nb", "a\nc").ToText("old.txt", "new.txt"));
// --- old.txt
// +++ new.txt
// @@ -1,2 +1,2 @@
//  a
// -b
// \ No newline at end of file
// +c
// \ No newline at end of file
```

- A hunk header gives the old and the new range as `start,count`, as `start` alone when the count is 1, and as the number of the line before it followed by `,0` when the count is 0.
- Each line starts with a space for context, `-` for a deleted line or `+` for an inserted line, and ends with its own line ending.
- A line without a line ending is followed by a line feed and the line `\ No newline at end of file`.
- Header and marker lines end with `\n`.
- Two equal texts give `""`, as GNU diff writes nothing for equal files.

This is not the patch text of [`PatchList.ToText`](FORMATS.md#patch-text), and `PatchList.Parse` does not read it. See [Text formats](FORMATS.md#unified-diff-text) for the differences.

## Immutable results

`UnifiedDiff`, `DiffHunk` and `DiffLine` are immutable records with value equality, and can be shared between threads.
