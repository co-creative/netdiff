# diff-render-model Specification

## Purpose
TBD - created by archiving change v2-review-foundations. Update Purpose after archive.
## Requirements
### Requirement: Line diff model with hunks
`UnifiedDiff.Create(string oldText, string newText, UnifiedDiffOptions? options = null, CancellationToken cancellationToken = default)` SHALL return an immutable `UnifiedDiff` whose `Hunks` are an ordered `ImmutableArray<DiffHunk>`. It SHALL be computed from a line-granularity diff of the two texts. Each `DiffHunk` SHALL have `OldStart`, `OldCount`, `NewStart`, `NewCount` and `Lines` (an `ImmutableArray<DiffLine>`). Each `DiffLine` SHALL have `Kind` (`Context`, `Deleted` or `Inserted`), `OldLineNumber` (`int?`, null for inserted lines), `NewLineNumber` (`int?`, null for deleted lines), `Text` (the line without its line ending) and `LineEnding` (`"\r\n"`, `"\n"` or `""` for a last line without one). Line numbers SHALL be 1-based. Within a hunk, the deleted lines of a change SHALL come before its inserted lines.

#### Scenario: One changed line
- **WHEN** `UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n")` is called
- **THEN** there is one hunk with `OldStart` 1, `OldCount` 3, `NewStart` 1 and `NewCount` 3, and its lines are `Context "a"` (old 1, new 1), `Deleted "b"` (old 2), `Inserted "B"` (new 2) and `Context "c"` (old 3, new 3)

#### Scenario: Identical texts
- **WHEN** `UnifiedDiff.Create("a\nb\n", "a\nb\n")` is called
- **THEN** `Hunks` is empty

#### Scenario: Windows line endings
- **WHEN** `UnifiedDiff.Create("a\r\nb\r\n", "a\r\nc\r\n")` is called
- **THEN** the deleted line has `Text` `"b"` and `LineEnding` `"\r\n"`, and the inserted line has `Text` `"c"` and `LineEnding` `"\r\n"`

### Requirement: Context lines and hunk boundaries
`UnifiedDiffOptions.ContextLines` (default 3, at least 0) SHALL set how many unchanged lines are shown before and after each change. Two changes SHALL share a hunk when at most `2 × ContextLines` unchanged lines lie between them; otherwise they SHALL be in separate hunks. A negative `ContextLines` SHALL throw `ArgumentOutOfRangeException`.

#### Scenario: Distant changes give two hunks
- **WHEN** the texts `"1\n2\n3\n4\n5\n6\n7\n8\n9\n10\n"` and the same text with line `2` replaced by `"two"` and line `9` by `"nine"` are compared with `ContextLines = 1`
- **THEN** there are two hunks: the first with `OldStart` 1 and `OldCount` 3, the second with `OldStart` 8 and `OldCount` 3

#### Scenario: Close changes share a hunk
- **WHEN** the same texts are compared with `ContextLines = 3`
- **THEN** there is one hunk, with `OldStart` 1 and `OldCount` 10

### Requirement: Inline changes
For each run of deleted lines followed by inserted lines, the model SHALL diff the deleted lines against the inserted lines at `UnifiedDiffOptions.InlineGranularity` (a `DiffGranularity?`: `Word` by default, `Character`, or `null` for no inline changes; `Line` is rejected with `ArgumentOutOfRangeException`), with `DiffCleanup.Semantic` and no time limit, and SHALL record, on each line, `Changes`: an ordered `ImmutableArray` of ranges (`Start`, `Length`, within `Text`) that were deleted from a deleted line or inserted into an inserted line. Line endings SHALL never be part of a range. With `None`, or for context lines, `Changes` SHALL be empty.

#### Scenario: Word-level inline change
- **WHEN** `UnifiedDiff.Create("The cat sat.\n", "The cart sat.\n")` is called
- **THEN** the deleted line `"The cat sat."` has one change at `Start` 4 with `Length` 3, and the inserted line `"The cart sat."` has one change at `Start` 4 with `Length` 4

#### Scenario: Character-level inline change
- **WHEN** the same texts are compared with `InlineGranularity = DiffGranularity.Character`
- **THEN** the deleted line has no changes and the inserted line has one change at `Start` 6 with `Length` 1

### Requirement: Unified diff text
`UnifiedDiff.ToText()` SHALL write the hunks in the GNU unified diff format: a header `@@ -<old> +<new> @@` per hunk, where a range is written `start,count`, as `start` alone when the count is 1, and as `<line before>,0` when the count is 0; then one line per `DiffLine`, prefixed `" "`, `"-"` or `"+"`, followed by its own line ending; a line without a line ending SHALL be followed by `"\n"` and then the line `\ No newline at end of file` and `"\n"`. `UnifiedDiff.ToText(string oldName, string newName)` SHALL first write `--- <oldName>` and `+++ <newName>` lines. The text SHALL use `"\n"` for its own header and marker lines. Identical texts SHALL give an empty string.

#### Scenario: One changed line as text
- **WHEN** `UnifiedDiff.Create("a\nb\nc\n", "a\nB\nc\n").ToText()` is called
- **THEN** it returns `"@@ -1,3 +1,3 @@\n a\n-b\n+B\n c\n"`

#### Scenario: Insertion without context
- **WHEN** `UnifiedDiff.Create("a\n", "a\nb\n", new UnifiedDiffOptions { ContextLines = 0 }).ToText()` is called
- **THEN** it returns `"@@ -1,0 +2 @@\n+b\n"`

#### Scenario: Missing final line ending
- **WHEN** `UnifiedDiff.Create("a\nb", "a\nc").ToText()` is called
- **THEN** it returns `"@@ -1,2 +1,2 @@\n a\n-b\n\\ No newline at end of file\n+c\n\\ No newline at end of file\n"`

#### Scenario: File names
- **WHEN** `UnifiedDiff.Create("a\n", "b\n").ToText("old.txt", "new.txt")` is called
- **THEN** it returns `"--- old.txt\n+++ new.txt\n@@ -1 +1 @@\n-a\n+b\n"`

### Requirement: The model is immutable and deterministic
`UnifiedDiff`, `DiffHunk` and `DiffLine` SHALL be immutable and safe to share between threads. `UnifiedDiff.Create` SHALL compute its diffs without a time limit, so equal inputs and options give equal models. Cancellation SHALL throw `OperationCanceledException`.

#### Scenario: Repeated creation gives equal output
- **WHEN** `UnifiedDiff.Create` is called twice with the same texts and options
- **THEN** the two results give the same `ToText()` and the same hunks, lines and changes

### Requirement: PrettyHtml is kept as the original's rendering
`DiffList.PrettyHtml` SHALL stay and SHALL produce the same HTML as in 1.0 and as the original's `diff_prettyHtml`. It SHALL NOT be extended; its documentation SHALL point to `UnifiedDiff` for presenting diffs.

#### Scenario: PrettyHtml unchanged
- **WHEN** `PrettyHtml()` is called on `Equal("a\n")`, `Delete("<B>b</B>")`, `Insert("c&d")`
- **THEN** it returns `"<span>a&para;<br></span><del style=\"background:#ffe6e6;\">&lt;B&gt;b&lt;/B&gt;</del><ins style=\"background:#e6ffe6;\">c&amp;d</ins>"`

