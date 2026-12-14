# Release notes

## 1.0.0

The first release as the NuGet package Net.Code.DiffMatchPatch. Earlier versions of this code were published only as source, in the namespace `DiffMatchPatch`.

### Changed

- **New name.** The namespace is `Net.Code.DiffMatchPatch`. Replace `using DiffMatchPatch;` with `using Net.Code.DiffMatchPatch;`.
- **`Diff.Compute` returns a `DiffResult`**, an immutable `IReadOnlyList<Diff>`, instead of an `ImmutableList<Diff>`. `MakeHumanReadable` and `OptimizeForMachineProcessing` still return an `IImmutableList<Diff>`.
- **Range-based diff engine.** Diffs are computed and cleaned up as positions in the two texts; strings are created once, for the result. In the benchmarks, diffs and patches allocate 50 to 80 times less memory than before, at the same or a slightly better speed. See [Performance](PERFORMANCE.md).
- **Fewer dependencies.** The package depends on `System.Collections.Immutable` only.

### Fixed

- The semantic cleanup run by `MakeHumanReadable`, and by `Diff.Compute` in line mode, could repeat an equality, so `Text1()` and `Text2()` no longer gave the input texts.
- The semantic cleanup now treats any control whitespace as a line break, as the original does.
- `Patch.Compute` could drop a short equality whose text matched the last diff.
- `Patch.Compute(text1, text2)` without a time limit split the texts on a common substring, which can give a longer diff. It now does that only with a time limit, as `Diff.Compute` and the original do.
- `Patch.Compute(text1, diffs)` now uses its `patchMargin`.
- `Apply` now uses `PatchSettings.PatchMargin`; it always used 4.
- `PatchList.Parse` throws an `ArgumentException` for a line that does not start with a space, `-`, `+` or `@`, as the original does. It read such a line as unchanged text.
