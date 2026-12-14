# Performance

The diff engine works on ranges of the two input texts instead of on strings. Merging, shifting and cleaning up a diff only changes start positions and lengths; the strings of the result are created once, at the end. Working lists come from `ArrayPool`, so a character-level diff allocates almost nothing apart from its result.

## Measurements

The benchmarks in `Net.Code.DiffMatchPatch.PerformanceTest` diff two versions of a text of about 200 lines, 13 KB and 12 KB (`Speedtest1.txt` and `Speedtest2.txt`), with a time limit of 5 seconds. They were measured with BenchmarkDotNet when the range-based engine was introduced, against the string-based engine before it:

| Benchmark | Before | After |
|---|---|---|
| `Diff.Compute`, line mode | 62.7 ms, 7,872 KB | 58.0 ms, 165 KB |
| `Diff.Compute`, character mode | 155.8 ms, 6,983 KB | 149.9 ms, 120 KB |
| `Patch.Compute` | 63.9 ms, 10,608 KB | 59.6 ms, 134 KB |

Times depend on the machine; the allocations do not.

## Run the benchmarks

```bash
dotnet run --project Net.Code.DiffMatchPatch.PerformanceTest -c Release
```

The project is a BenchmarkDotNet `BenchmarkSwitcher`: it asks which benchmarks to run, or takes a filter such as `--filter *Compute*`.

## Make diffs faster

- Keep [line mode](DIFFS.md#line-mode) on (the default) for texts with many lines.
- Set a [time limit](DIFFS.md#timeouts-and-cancellation) for large texts that may have little in common. Finding the shortest diff takes time proportional to the length of the texts times the number of differences.
