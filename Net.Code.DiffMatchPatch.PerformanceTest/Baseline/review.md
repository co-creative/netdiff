# Net.Code.DiffMatchPatch 2.0.0: review benchmarks

`ReviewBenchmarks` (review-proposal-model task 9), measured on 20 December 2026 on a different machine from
[2.0.0.md](2.0.0.md), so not comparable with it. Run from `Net.Code.DiffMatchPatch.PerformanceTest`:

```bash
dotnet run -c Release -- --filter '*ReviewBenchmarks*'
```

The text is generated (about 1 MB, 16,000 lines with a unique number and pseudo-word each); see the class's
documentation for the edits and proposals.

## ReviewBenchmarks
```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10253)
AMD Ryzen 9 9900X3D 4.40GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v4

Toolchain=InProcessEmitToolchain  

```
| Method                        | Mean           | Error        | StdDev       | Gen0      | Gen1      | Gen2      | Allocated |
|------------------------------ |---------------:|-------------:|-------------:|----------:|----------:|----------:|----------:|
| FromEditsExact                |    46,449.0 μs |    910.82 μs |    935.35 μs |         - |         - |         - |    2.3 MB |
| FromEditsWhitespaceNormalized |    59,252.3 μs |    881.75 μs |    781.65 μs |  111.1111 |  111.1111 |  111.1111 |  14.63 MB |
| FromEditsFuzzy                | 2,166,546.4 μs | 18,297.09 μs | 17,115.11 μs | 3000.0000 | 3000.0000 | 3000.0000 | 211.77 MB |
| Render                        |     1,576.9 μs |     28.53 μs |     26.69 μs |  109.3750 |  101.5625 |   95.7031 |   4.89 MB |
| Review                        |    12,479.8 μs |    248.31 μs |    232.27 μs |  406.2500 |  390.6250 |  109.3750 |  19.56 MB |
| ThousandDecisions             |       585.4 μs |     11.68 μs |     12.50 μs |   51.7578 |    6.8359 |         - |   2.51 MB |
| RebaseSmallChanges            |    10,420.8 μs |    205.15 μs |    228.02 μs |  500.0000 |  453.1250 |  156.2500 |  22.09 MB |
| RebaseRewriteLine             |    58,037.4 μs |  1,014.52 μs |    948.98 μs |  333.3333 |  111.1111 |         - |  30.06 MB |
| RebaseRewriteWord             |   936,309.9 μs | 10,196.45 μs |  9,038.89 μs |         - |         - |         - |  32.69 MB |
| Merge                         |     6,277.8 μs |    117.61 μs |    104.26 μs |  210.9375 |  148.4375 |   62.5000 |  10.09 MB |
| Serialize                     |     4,092.5 μs |     81.15 μs |     75.91 μs |  148.4375 |  132.8125 |   93.7500 |   7.99 MB |
| Deserialize                   |    18,909.9 μs |    371.00 μs |    427.25 μs |  375.0000 |  343.7500 |   93.7500 |  19.75 MB |

