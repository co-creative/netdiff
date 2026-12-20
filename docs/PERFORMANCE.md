# Performance

The diff engine works on ranges of the two input texts instead of on strings. Merging, shifting and cleaning up a diff only changes start positions and lengths; the strings of the result are created once, at the end. Working lists come from `ArrayPool`. Word and line diffs work the same way: each token is a range of its text, encoded as one character, and each diff of the result is one substring of its input.

This page gives the BenchmarkDotNet results for 2.0.0 and, where 2.0 changed an existing method, for 1.0.0. All numbers below are measured; times depend on the machine and the runtime.

## Test setup

All results on this page, except [Review](#review), were measured on the same machine and toolchain:

- Intel Core Ultra 7 268V 2.20 GHz, 8 cores, Windows 11 (10.0.26300)
- .NET SDK 11.0.101, .NET 11.0.1, X64 RyuJIT x86-64-v3
- BenchmarkDotNet 0.15.8, `InProcessEmitToolchain` (the benchmarks run in process)

The texts:

- `Speedtest1.txt` and `Speedtest2.txt`: two versions of a text of about 200 lines, about 13 KB and 12 KB.
- A synthetic prose corpus (`ProseCorpus.cs`): pseudo-words made by a generator with a fixed seed, not real text. About 700 KB in paragraphs, with more than 43,690 distinct words, so it passes the [word token limit](DIFFS.md#token-limit). The second text has about one changed, deleted or inserted word in 150.

Mean times; "Allocated" is the memory allocated per operation. The full BenchmarkDotNet output, with errors and standard deviations, is in [`Net.Code.DiffMatchPatch.PerformanceTest/Baseline`](https://github.com/jhgbrt/diff-match-patch/tree/master/Net.Code.DiffMatchPatch.PerformanceTest/Baseline) (`1.0.0.md` and `2.0.0.md`).

## Diff and patch: 1.0 and 2.0

`Speedtest1.txt` to `Speedtest2.txt`, with a time limit of 5 seconds, as the 1.0 benchmarks used:

| Benchmark | 1.0.0 | 2.0.0 |
|---|---|---|
| `Diff.Compute`, line speed-up | 71.8 ms, 206 KB | 61.0 ms, 200 KB |
| `Diff.Compute`, `LineSpeedup = false` | 183.4 ms, 248 KB | 153.6 ms, 215 KB |
| `Patch.Compute` | 68.4 ms, 179 KB | 62.2 ms, 154 KB |

The 1.0 and 2.0 columns come from separate runs. 2.0 does not change the diff algorithm or the results at `Character` granularity.

## Apply: 1.0 and 2.0

The patches from `Speedtest1.txt` to `Speedtest2.txt`, applied to three texts: `Speedtest1.txt` itself (exact), a copy with a marker inserted every 400 characters and every 97th letter changed (fuzzy), and a copy with every letter shifted so that no patch matches (failing).

| Target | 1.0.0 | 2.0.0 |
|---|---|---|
| Exact | 786 µs, 6,632 KB | 1,063 µs, 6,632 KB |
| Fuzzy | 2,196 µs, 6,480 KB | 2,393 µs, 6,483 KB |
| Failing | 8,504 µs, 712 KB | 7,376 µs, 714 KB |

`Apply` on the exact target takes about 35% longer in 2.0 and allocates the same. On the fuzzy target the difference is smaller than the spread of the 1.0 measurement (standard deviation 279 µs). On the failing target 2.0 was faster in this run. The text that `Apply` produces is the same in both versions.

## Granularity

`Diff.Compute` with the default options (no time limit, no cleanup) at each granularity. `Character` uses the line speed-up, which is on by default.

| Texts | `Character` | `Word` | `Line` |
|---|---|---|---|
| Speed-test files | 58.9 ms, 196 KB | 19.5 ms, 187 KB | 0.19 ms, 90 KB |
| Prose corpus | 10.6 ms, 2,002 KB | 1,017 ms, 16,027 KB | 6.6 ms, 2,489 KB |

On the speed-test files, a word diff took a third of the time of a character diff, and a line diff much less. On the prose corpus, a word diff took about 1 second, a hundred times longer than a character diff. The character diff uses the line speed-up: it compares the lines first (each paragraph of the corpus is one line) and diffs only the changed lines character by character. A word diff has no such speed-up: it computes the exact diff over the word tokens of the text, up to the [token limit](DIFFS.md#token-limit), and the time for that grows with the number of tokens times the number of differences.

For large texts at `Word` granularity, set a [`Timeout`](DIFFS.md#timeouts-and-cancellation).

## Merge

`Merge.Compute` with `Speedtest1.txt` as the base. Each side inserts a word into some lines: three lines each, far apart (few changes); every fourth line on alternating sides (many changes); or the same lines, every third, with different words (many conflicts).

| Changes | `Line` | `Word` |
|---|---|---|
| Few | 125 µs, 161 KB | 674 µs, 277 KB |
| Many | 250 µs, 277 KB | 845 µs, 329 KB |
| Many conflicts | 278 µs, 297 KB | 894 µs, 328 KB |

`Merge.Compute` diffs without a time limit, so that its result depends only on its arguments. The prose results above apply to it too: on large texts at `Word` granularity, it can take long, and only the `CancellationToken` stops it.

## Rendering

`UnifiedDiff.Create` on the speed-test files, and on `Speedtest1.txt` against a copy in which every letter is changed (fully rewritten), without inline changes (`InlineGranularity = null`) and with word-level inline changes (the default):

| Texts | No inline changes | Word inline changes |
|---|---|---|
| Speed-test files | 226 µs, 173 KB | 3,131 µs, 420 KB |
| Fully rewritten | 379 µs, 204 KB | 4,549 µs, 769 KB |

The inline diff runs over each whole block of changed lines; in the fully rewritten file, every line with a letter is changed, so the blocks cover nearly the whole text. `UnifiedDiff.Create` has no time limit; it honours its `CancellationToken`.

## Change sets

Change sets over `Speedtest1.txt`, with generated edits (replace, insert or delete up to 3 characters) every 4 to 23 characters, and the change set of the diff from `Speedtest1.txt` to `Speedtest2.txt`:

| Benchmark | Time | Allocated |
|---|---|---|
| `MapRange`, one call | 84 ns | 0 B |
| `Compose` of two generated sets | 45.0 µs | 134 KB |
| `MapThrough` of two generated sets | 34.5 µs | 124 KB |
| `MapThrough` of two generated sets, with `BaseText` | 44.2 µs | 141 KB |
| `MapThrough` of the diff's set through a generated set, with `BaseText` | 48.1 µs | 144 KB |

## Review

The [review API](REVIEW.md) on a generated text of about 1 MB: 16,000 lines, each with a unique number and pseudo-word, so that edits anchor at one place. Measured on another machine than the tables above, so the numbers are not comparable with them: AMD Ryzen 9 9900X3D, Windows 11, .NET SDK 11.0.100, .NET 11.0.0, X64 RyuJIT x86-64-v4, BenchmarkDotNet 0.15.8, `InProcessEmitToolchain`. The full output is `review.md` in the [baseline folder](https://github.com/jhgbrt/diff-match-patch/tree/master/Net.Code.DiffMatchPatch.PerformanceTest/Baseline).

| Benchmark | Time | Allocated |
|---|---|---|
| `Proposal.FromEdits`, 1,000 exact edits | 46.4 ms | 2.3 MB |
| `Proposal.FromEdits`, 1,000 edits anchored with white space normalised | 59.3 ms | 14.6 MB |
| `Proposal.FromEdits`, 100 fuzzy edits (`AllowFuzzy`, threshold 0.2) | 2,167 ms | 212 MB |
| `Render`, 10,000 changes | 1.58 ms | 4.9 MB |
| `Review()`, 10,000 changes, with a brief | 12.5 ms | 19.6 MB |
| 1,000 decisions, one after the other | 0.59 ms | 2.5 MB |
| `Rebase` after 100 small base changes (a `ChangeSet`) | 10.4 ms | 22.1 MB |
| `Rebase` after a rewrite of the middle third, `Line` granularity | 58.0 ms | 30.1 MB |
| `Rebase` after a rewrite of the middle third, `Word` granularity | 936 ms | 32.7 MB |
| `Merge` of two proposals of 5,000 changes, half overlapping | 6.28 ms | 10.1 MB |
| `ProposalJson.Serialize`, 10,000 changes | 4.09 ms | 8.0 MB |
| `ProposalJson.Deserialize`, 10,000 changes | 18.9 ms | 19.8 MB |

A fuzzy edit searches the whole base with Bitap; exact and white-space anchoring are an `IndexOf` per edit. A rebase that computes the diff between the bases costs what that diff costs: the rewrite at the default `Character` granularity takes longer than the in-process benchmark allows, so it is not in the table (see [Rebase options](REVIEW_REBASE.md#options)).

## History: the range-based engine

When the range-based engine was introduced, before 1.0.0, it was measured against the string-based engine before it, on the same speed-test files with a time limit of 5 seconds. The machine and toolchain of that run were not recorded, so these numbers are not comparable with the tables above:

| Benchmark | Before | After |
|---|---|---|
| `Diff.Compute`, line speed-up | 62.7 ms, 7,872 KB | 58.0 ms, 165 KB |
| `Diff.Compute`, no line speed-up | 155.8 ms, 6,983 KB | 149.9 ms, 120 KB |
| `Patch.Compute` | 63.9 ms, 10,608 KB | 59.6 ms, 134 KB |

## Run the benchmarks

The benchmarks read `Speedtest1.txt` and `Speedtest2.txt` from the current folder, so run them from the project folder:

```bash
cd Net.Code.DiffMatchPatch.PerformanceTest
dotnet run -c Release -- --filter '*GranularityBenchmarks*'
```

The project is a BenchmarkDotNet `BenchmarkSwitcher`: without a filter it asks which benchmarks to run. The classes are `DiffBenchmark`, `ApplyBenchmark`, `GranularityBenchmarks`, `MergeBenchmarks`, `UnifiedDiffBenchmarks`, `ChangeSetBenchmarks` and `ReviewBenchmarks`. The benchmarks run in process (`InProcessEmitToolchain`), because BenchmarkDotNet 0.15 does not recognise `net11.0` for its out-of-process toolchain.

## Make diffs faster

- Keep the [line speed-up](DIFFS.md#line-speed-up) on (the default) for texts with many lines.
- Use `Line` granularity when lines are the unit you need; it was the fastest granularity on both test texts.
- Set a [time limit](DIFFS.md#timeouts-and-cancellation) for large texts that may have little in common, and for large texts at `Word` granularity. Finding the shortest diff takes time proportional to the length of the texts times the number of differences.
