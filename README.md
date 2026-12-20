# diff-match-patch

`Net.Code.DiffMatchPatch` is a C# library for diffing, matching and patching plain text. It finds the differences between two texts, by character, word or line, turns them into patches, and applies those patches to a text that may have changed in the meantime, reporting how and where each patch applied. It also merges two edited versions of a text with explicit conflicts, maps positions through edits, gives a model of a line diff (hunks, line numbers, inline changes) that a UI can show, and has an experimental API for reviewing the changes agents propose.

It started as the C# port of Neil Fraser's [diff-match-patch](https://github.com/google/diff-match-patch). The algorithms and the text formats are the same; the API is a small object model with immutable results. The [release notes](https://jhgbrt.github.io/diff-match-patch/RELEASE_NOTES.html) list where 2.0 differs from 1.0 and from the original.

**Documentation: [jhgbrt.github.io/diff-match-patch](https://jhgbrt.github.io/diff-match-patch/)** · **[Playground](https://jhgbrt.github.io/diff-match-patch/playground/)**: diff, patch, merge and review your own texts, or run the examples, in the browser.

## Install

    dotnet add package Net.Code.DiffMatchPatch

The package targets .NET 10 and .NET Standard 2.1, so it runs on .NET Core 3.0 and later.

## Example

```csharp
using Net.Code.DiffMatchPatch;

var original = "Hello world. This is the first version of the text.";
var edited = "Hello, world! This is the second version of the text.";

// The differences, cleaned up so that a person can read them.
foreach (var diff in Diff.Compute(original, edited).MakeHumanReadable())
{
    Console.WriteLine($"{diff.Operation}: '{diff.Text}'");
}

// A patch, as text you can store or send.
var patchText = Patch.Compute(original, edited).ToText();

// Read the patch back and apply it.
var result = PatchList.Parse(patchText).Apply(original);
Console.WriteLine(result.Text == edited); // True
```

### Reviewing agent edits

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "The Buyer shall pay within 30 days. The Buyer may terminate.",
    [new Intent("i1", "Use the defined term Purchaser")],
    [new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All }]);

Console.WriteLine(proposal.AcceptIntent("i1").Apply());
// The Purchaser shall pay within 30 days. The Purchaser may terminate.
```

The review types are experimental: suppress `DMP0001` to use them.

The documentation covers [diffs](https://jhgbrt.github.io/diff-match-patch/DIFFS.html), [cleanups](https://jhgbrt.github.io/diff-match-patch/CLEANUP.html), [patches](https://jhgbrt.github.io/diff-match-patch/PATCHES.html), [fuzzy patching](https://jhgbrt.github.io/diff-match-patch/FUZZY_PATCHING.html), [change sets](https://jhgbrt.github.io/diff-match-patch/CHANGE_SETS.html), [three-way merge](https://jhgbrt.github.io/diff-match-patch/MERGE.html), [rendering diffs](https://jhgbrt.github.io/diff-match-patch/RENDERING.html), [reviewing proposed changes](https://jhgbrt.github.io/diff-match-patch/REVIEW.html) and [agent edits](https://jhgbrt.github.io/diff-match-patch/AGENT_EDITS.html), the [text formats](https://jhgbrt.github.io/diff-match-patch/FORMATS.html), and a [map from the original API](https://jhgbrt.github.io/diff-match-patch/COMING_FROM_GOOGLE.html).

## Build

- Build and test: `dotnet test Net.Code.DiffMatchPatch.slnx -c Release`
- Documentation site with the playground: `tools/build-site.sh _site` (the pages alone: `dotnet run --project Net.Code.DiffMatchPatch.Site -c Release -- docs _site`), then serve `_site` over HTTP (for example `python -m http.server -d _site`). The build fails on broken links and on pages missing from `docs/site.json`.
- Documentation examples: `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and runs those that state their output in `// ...` comments. Mark a block ```` ```csharp fragment ```` to skip it.
- Benchmarks: from the `Net.Code.DiffMatchPatch.PerformanceTest` folder, `dotnet run -c Release -- --filter '*'`. See [Performance](https://jhgbrt.github.io/diff-match-patch/PERFORMANCE.html).

## Licence

Apache License 2.0, like the original diff-match-patch.
