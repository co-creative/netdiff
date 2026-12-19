# diff-granularity Specification

## Purpose
TBD - created by archiving change v2-review-foundations. Update Purpose after archive.
## Requirements
### Requirement: Diff granularity is an option of Diff.Compute
`Diff.Compute(string text1, string text2, DiffOptions? options = null, CancellationToken cancellationToken = default)` SHALL accept a `DiffOptions.Granularity` of `DiffGranularity.Character`, `DiffGranularity.Word` or `DiffGranularity.Line`. The default SHALL be `Character`, which SHALL give the same diffs as `Diff.Compute` in 1.0 and as the original's `diff_main` with the same line speed-up and time limit.

#### Scenario: Character granularity is the default
- **WHEN** `Diff.Compute("The cat sat.", "The cart sat.")` is called without options
- **THEN** the result is `Equal("The ca")`, `Insert("r")`, `Equal("t sat.")`

#### Scenario: Character granularity matches the original
- **WHEN** a pair of texts from the differential test corpus is diffed with `DiffGranularity.Character`
- **THEN** the result equals the original's `diff_main` result for the same texts, line speed-up setting and no time limit

### Requirement: Every boundary of a word or line diff is a token boundary
For `Word` and `Line` granularity, every start and end of every `Diff` in the result SHALL fall on a token boundary of the text it comes from, as tokens are defined in this capability. A token SHALL never be split between two diffs.

#### Scenario: Word granularity replaces whole words
- **WHEN** `Diff.Compute("The cat sat.", "The cart sat.", new DiffOptions { Granularity = DiffGranularity.Word })` is called
- **THEN** the result is `Equal("The ")`, `Delete("cat")`, `Insert("cart")`, `Equal(" sat.")`

#### Scenario: Line granularity replaces whole lines
- **WHEN** `Diff.Compute("alpha\nbeta\ngamma\n", "alpha\nbeta2\ngamma\n", new DiffOptions { Granularity = DiffGranularity.Line })` is called
- **THEN** the result is `Equal("alpha\n")`, `Delete("beta\n")`, `Insert("beta2\n")`, `Equal("gamma\n")`

### Requirement: Diff texts concatenate back to the inputs at every granularity
For every granularity, `result.Text1()` SHALL equal `text1` and `result.Text2()` SHALL equal `text2`, character for character, including whitespace, line breaks and surrogate pairs.

#### Scenario: Round trip with whitespace and line breaks
- **WHEN** `"a  b\r\nc"` and `"a b\r\nc d"` are diffed with `DiffGranularity.Word`
- **THEN** `Text1()` of the result is `"a  b\r\nc"` and `Text2()` is `"a b\r\nc d"`

#### Scenario: Round trip with a surrogate pair
- **WHEN** `"I \U0001F600 it"` and `"I \U0001F622 it"` are diffed with `DiffGranularity.Word`
- **THEN** the result is `Equal("I ")`, `Delete("\U0001F600")`, `Insert("\U0001F622")`, `Equal(" it")`, and no diff text starts or ends inside the surrogate pair

### Requirement: Line tokens
A line token SHALL be a run of characters up to and including a line feed (`\n`), or the remaining characters after the last line feed if the text does not end with one. A carriage return (`\r`) SHALL be an ordinary character of its line, as in the original's `diff_linesToChars`.

#### Scenario: Last line without a line feed
- **WHEN** `"a\nb"` and `"a\nc"` are diffed with `DiffGranularity.Line`
- **THEN** the result is `Equal("a\n")`, `Delete("b")`, `Insert("c")`

#### Scenario: A changed line ending is a changed line
- **WHEN** `"a\r\nb\n"` and `"a\nb\n"` are diffed with `DiffGranularity.Line`
- **THEN** the result is `Delete("a\r\n")`, `Insert("a\n")`, `Equal("b\n")`

### Requirement: Word tokens
Word tokenization SHALL work on Unicode code points (a surrogate pair is one code point; a lone surrogate is a code point of its own) and SHALL use the Unicode general category reported by `CharUnicodeInfo`. A word token SHALL be one of:
1. a maximal run of word code points: letters (Lu, Ll, Lt, Lm, Lo), marks (Mn, Mc, Me), numbers (Nd, Nl, No) and connector punctuation (Pc), except the ideographic code points of rule 2;
2. a single ideographic or kana code point, that is one in U+2E80–U+2FDF, U+3005–U+3007, U+3021–U+3029, U+3038–U+303B, U+3040–U+309F, U+30A0–U+30FF, U+31F0–U+31FF, U+3400–U+4DBF, U+4E00–U+9FFF, U+F900–U+FAFF, U+FF66–U+FF9F or U+20000–U+3FFFF;
3. a line break: `"\r\n"`, `"\n"` or `"\r"`;
4. a maximal run of other white space (category Zs, and the control characters `\t`, `\v`, `\f`);
5. any other single code point (punctuation, symbols, emoji, other controls).

#### Scenario: Punctuation is a token of its own
- **WHEN** `"Hello, world!"` and `"Hello world!"` are diffed with `DiffGranularity.Word`
- **THEN** the result is `Equal("Hello")`, `Delete(",")`, `Equal(" world!")`

#### Scenario: Accented letters and combining marks stay inside the word
- **WHEN** `"café crème"` (with `é` written as `e` followed by U+0301) and `"café noire"` (same `é`) are diffed with `DiffGranularity.Word`
- **THEN** the result is `Equal("café ")`, `Delete("crème")`, `Insert("noire")`, with the combining mark inside the equal text

#### Scenario: Ideographs are tokens one by one
- **WHEN** `"我爱猫"` and `"我爱狗"` are diffed with `DiffGranularity.Word`
- **THEN** the result is `Equal("我爱")`, `Delete("猫")`, `Insert("狗")`

#### Scenario: Line breaks separate words
- **WHEN** `"one\ntwo"` and `"one\nthree"` are diffed with `DiffGranularity.Word`
- **THEN** the result is `Equal("one\n")`, `Delete("two")`, `Insert("three")`

### Requirement: Cleanup at token level
`DiffOptions.Cleanup` SHALL accept `DiffCleanup.None` (default), `DiffCleanup.Semantic` and `DiffCleanup.Efficiency`. For `Word` and `Line` granularity the cleanup SHALL run on the token sequence before the tokens are turned back into text, so the result keeps the token-boundary guarantee; for `Efficiency`, `DiffOptions.EditCost` SHALL count tokens. The token-level semantic cleanup SHALL NOT run the original's boundary-scoring step (`diff_cleanupSemanticLossless`) on the encoded token characters, whose values carry no meaning; it SHALL run only the equality elimination and the overlap extraction. For `Character` granularity the cleanups SHALL be the original's `diff_cleanupSemantic` and `diff_cleanupEfficiency`. `MakeHumanReadable` and `OptimizeForMachineProcessing` applied afterwards SHALL work on characters and MAY move boundaries off token boundaries; their documentation SHALL say so.

#### Scenario: Semantic cleanup keeps word boundaries
- **WHEN** `"The quick brown fox"` and `"The slow brown dog"` are diffed with `DiffGranularity.Word` and `DiffCleanup.Semantic`
- **THEN** every diff in the result starts and ends on a word token boundary, `Text1()` is `"The quick brown fox"` and `Text2()` is `"The slow brown dog"`

### Requirement: Line speed-up applies to character granularity only
`DiffOptions.LineSpeedup` (default `true`, the 1.0 `checklines`) SHALL apply only when the granularity is `Character`. For `Word` and `Line` it SHALL have no effect.

#### Scenario: Line speed-up is ignored for line granularity
- **WHEN** the same pair of texts is diffed with `DiffGranularity.Line`, once with `LineSpeedup = true` and once with `LineSpeedup = false`
- **THEN** both results are equal

### Requirement: Token count limit
Word and line diffs encode each distinct token as one `char`, as the original's line mode does. When the texts contain more distinct tokens than fit (at most 43,690 for `text1`, 65,535 for both texts together), the remainder of the text that needs a new token SHALL become one token. The result SHALL still concatenate back to the inputs and SHALL still have its boundaries on token boundaries, where the remainder counts as one token.

#### Scenario: Overflow keeps the result valid
- **WHEN** `text1` is the words `"w0 w1 w2 … w69999"` and `text2` is the same text with `"w5"` replaced by `"x5"`, diffed with `DiffGranularity.Word`
- **THEN** `Text1()` equals `text1`, `Text2()` equals `text2`, and the diff around `"w5"` is `Delete("w5")`, `Insert("x5")`

### Requirement: Time limit and cancellation
`DiffOptions.Timeout` (a `TimeSpan?`, default `null` for no limit) SHALL limit the time spent searching for a minimal diff, at every granularity; a diff cut short SHALL still be valid (it concatenates back to the inputs). As with the original's `Diff_Timeout`, setting a timeout SHALL also enable the half-match speed-up, which can give a non-minimal diff; without a timeout it SHALL NOT be used. Cancellation through the `CancellationToken` SHALL throw `OperationCanceledException`; unlike 1.0, a cancelled token SHALL NOT act as an expired time limit. A negative or zero `Timeout` SHALL throw `ArgumentOutOfRangeException`.

#### Scenario: Invalid timeout
- **WHEN** `Diff.Compute("a", "b", new DiffOptions { Timeout = TimeSpan.Zero })` is called
- **THEN** it throws `ArgumentOutOfRangeException`

#### Scenario: Cancelled diff
- **WHEN** `Diff.Compute` is called with a token that is already cancelled and two texts that differ
- **THEN** it throws `OperationCanceledException`

