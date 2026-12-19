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
```

## What next

- [Computing diffs](DIFFS.md): what a diff is, line mode, timeouts and cancellation.
- [Cleaning up diffs](CLEANUP.md): readable diffs and compact diffs.
- [Making and applying patches](PATCHES.md): the patch API and the patch text format.
- [Patching text that has changed](FUZZY_PATCHING.md): how fuzzy matching applies a patch to a different text.
