# Quickstart

This page builds a small console program that compares two versions of a text, makes a patch from the difference, and applies that patch.

## Create the project

```bash
dotnet new console -n DiffDemo
cd DiffDemo
dotnet add package Net.Code.DiffMatchPatch
```

## Compare, patch and apply

Replace `Program.cs` with:

```csharp
using Net.Code.DiffMatchPatch;

var original = "Hello world. This is the first version of the text.";
var edited = "Hello, world! This is the second version of the text.";

// 1. The differences, cleaned up so that a person can read them.
var diffs = Diff.Compute(original, edited).MakeHumanReadable();
foreach (var diff in diffs)
{
    Console.WriteLine($"{diff.Operation}: '{diff.Text}'");
}
// Equal: 'Hello'
// Insert: ','
// Equal: ' world'
// Delete: '.'
// Insert: '!'
// Equal: ' This is the '
// Delete: 'first'
// Insert: 'second'
// Equal: ' version of the text.'

// 2. The diffs hold both texts.
Console.WriteLine(diffs.Text1() == original); // True
Console.WriteLine(diffs.Text2() == edited); // True

// 3. A patch, as text you can store or send.
var patches = Patch.Compute(original, edited);
var patchText = patches.ToText();

// 4. Read the patch back and apply it to the original.
var applied = PatchList.Parse(patchText).Apply(original);
Console.WriteLine(applied.Text == edited); // True
Console.WriteLine(applied.Patches.Length); // 2
Console.WriteLine(applied.Patches[0].Status); // Exact
```

## Compare words

`Diff.Compute` compares characters by default. For text that people read, compare whole words:

```csharp
using Net.Code.DiffMatchPatch;

var original = "Hello world. This is the first version of the text.";
var edited = "Hello, world! This is the second version of the text.";

var words = Diff.Compute(original, edited, new DiffOptions { Granularity = DiffGranularity.Word });
foreach (var diff in words.Where(d => d.Operation != Operation.Equal))
{
    Console.WriteLine($"{diff.Operation}: '{diff.Text}'");
}
// Insert: ','
// Delete: '.'
// Insert: '!'
// Delete: 'first'
// Insert: 'second'
```

## Where to go next

- [Playground](PLAYGROUND.md): run these examples in your browser (each has a **Try it** link), or diff, patch, merge and review your own texts without code.
- [Computing diffs](DIFFS.md): what a diff is, character, word and line granularity, timeouts and cancellation.
- [Cleaning up diffs](CLEANUP.md): readable diffs and compact diffs.
- [Making and applying patches](PATCHES.md): the patch API and the patch text format.
- [Patching text that has changed](FUZZY_PATCHING.md): how fuzzy matching applies a patch to a different text, and what `Apply` reports per patch.
- [Change sets](CHANGE_SETS.md): edits anchored to a base text, and mapping positions through them.
- [Merging texts](MERGE.md): combine two edited versions of a text, with explicit conflicts.
- [Rendering diffs](RENDERING.md): hunks, line numbers and inline changes for a UI, and unified diff text.
