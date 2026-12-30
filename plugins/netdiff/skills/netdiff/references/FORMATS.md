<!-- Generated from docs/FORMATS.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Text formats and HTML

Diffs and patches can be written as text, to store them or to send them to another program. The delta and the patch text are the formats of the original diff-match-patch library, so the other implementations of that library (JavaScript, Python, Java and others) can read what this one writes, and the other way round. They are the same as in 1.0. The unified diff text is GNU diff's format, for people and line-based tools.

## Delta

A delta is a compact form of a diff for someone who already has the first text. It lists the operations, separated by tabs:

| Token | Meaning |
|---|---|
| `=4` | Keep the next 4 characters. |
| `-2` | Delete the next 2 characters. |
| `+ing` | Insert `ing`. |

Inserted text is escaped with `%xx` codes (UTF-8), as JavaScript's `encodeURI` does. Equal and deleted text is not in the delta at all, only its length.

```csharp
using Net.Code.DiffMatchPatch;

var diffs = Diff.Compute("skype", "skyping");
var delta = diffs.ToDelta();

// The tokens are separated by tabs; show them with a visible separator.
Console.WriteLine(delta.Replace("\t", " | ")); // =4 | -1 | +ing

var restored = DiffList.FromDelta("skype", delta);
Console.WriteLine(restored.Text2()); // skyping
```

`FromDelta` needs the first text, because the delta only gives the lengths of the parts that are kept or deleted. It reads the whole delta before it returns, and throws an `ArgumentException` when the delta is not valid or does not fit the length of the text.

## Patch text

`ToText` writes patches in a format close to the unified diff format of GNU diff. Each patch is a header followed by one line per diff:

```
@@ -7,13 +7,11 @@
 ick 
-brown
+red
  fox
```

- The header gives the start and length of the range in the first text, then in the second. Starts count from 1. A length of 1 is left out; a length of 0 comes with a start one lower, as in GNU diff.
- Each following line starts with a space for context, `-` for a deletion or `+` for an insertion.
- The text of each line is escaped with `%xx` codes, so a line break inside the text is written as `%0A` and does not end the line.

Unlike GNU diff, a line in a patch is not a line of the text: it is one diff, which can be part of a line or several lines. `PatchList.Parse` reads this format back into patches; see [Making and applying patches](PATCHES.md#write-and-read-patches-as-text).

## Unified diff text

`UnifiedDiff.ToText()` writes a line diff in the unified format that GNU `diff -u` writes, for people, agents and line-based tools. See [Rendering diffs](RENDERING.md) for the model behind it.

```csharp
using Net.Code.DiffMatchPatch;

Console.Write(UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n").ToText("old.txt", "new.txt"));
// --- old.txt
// +++ new.txt
// @@ -1,3 +1,3 @@
//  a
// -b
// +B
//  c
```

The two formats look alike but are not the same:

| | Patch text (`PatchList.ToText`) | Unified diff text (`UnifiedDiff.ToText`) |
|---|---|---|
| Comes from | The original diff-match-patch. | GNU diff. |
| A line is | One diff: part of a line, or several lines. | One line of the text. |
| Escaping | `%xx` codes; a line break in the text is `%0A`. | None; each line keeps its own line ending. |
| Header ranges | Characters. | Lines. |
| Read back by | `PatchList.Parse`. | Nothing in this library. |

`PatchList.Parse` does not read unified diff text, and `Apply` does not apply it.

## HTML

`PrettyHtml` renders diffs as HTML: inserted text in an `<ins>` element with a green background, deleted text in a `<del>` element with a red background, and equal text in a `<span>`. `&`, `<` and `>` are escaped, and line breaks are shown as `¶` followed by `<br>`.

```csharp
using Net.Code.DiffMatchPatch;

var html = Diff.Compute("a < b", "a <= b").PrettyHtml();
Console.WriteLine(html);
// <span>a &lt;</span><ins style="background:#e6ffe6;">=</ins><span> b</span>
```

The styles are inline, so the result shows the same anywhere. Wrap it in your own element, and use [`MakeHumanReadable`](CLEANUP.md) first for a readable result.

`PrettyHtml` is the original's `diff_prettyHtml`, kept unchanged. To present a diff in your own UI, use [`UnifiedDiff`](RENDERING.md): hunks with context, line numbers and inline changes, which you render as you like.
