---
title: Net.Code.DiffMatchPatch
layout: home
description: Diff, match and patch plain text in .NET. Compute the differences between two texts, turn them into patches, and apply those patches to text that has since changed.
---

<div class="home">
<section class="hero">
<div class="wrap">
<div>
<span class="badge"><b>{{version}}</b> · .NET 10 · .NET Standard 2.1 · Apache 2.0</span>
<h1>Diff, match and patch, <em>for .NET</em>.</h1>
<p>Net.Code.DiffMatchPatch finds the differences between two texts, by character, word or line, turns them into patches, and applies those patches to a text that may have changed in the meantime. It merges two edited versions of a text with explicit conflicts, gives a model of a diff that a UI can show, and lets people review the changes agents propose. It is a C# evolution of Neil Fraser's <a href="https://github.com/google/diff-match-patch">diff-match-patch</a>: the same algorithms and text formats, with immutable results.</p>
<div class="actions">
<a class="button primary large" href="QUICKSTART.html">Get started</a>
<a class="button large" href="INSTALL.html">Install</a>
<a class="button large" href="playground/">Try it in the browser</a>
</div>
<div class="install code-block"><code>dotnet add package Net.Code.DiffMatchPatch</code><button type="button" class="copy" aria-label="Copy command">Copy</button></div>
</div>
<div>

```csharp
using Net.Code.DiffMatchPatch;

var diffs = Diff.Compute("The cat sat on the mat.", "The dog sat on the log.")
    .MakeHumanReadable();

foreach (var diff in diffs)
{
    Console.WriteLine(diff);
}
// Diff(Equal,"The ")
// Diff(Delete,"cat")
// Diff(Insert,"dog")
// Diff(Equal," sat on the ")
// Diff(Delete,"mat")
// Diff(Insert,"log")
// Diff(Equal,".")
```

</div>
</div>
</section>

<section>
<div class="wrap">
<h2>Pick your way in</h2>
<p class="lead">Everything starts from two strings. <code>Diff.Compute</code> compares them; <code>Patch.Compute</code> turns the comparison into patches you can store, send and apply; <code>Merge.Compute</code> combines two edited versions of a base text.</p>
<div class="cards">
<a class="card" href="DIFFS.html"><span class="eyebrow">Compare</span><h3>Compute diffs</h3><p>The list of equal, deleted and inserted pieces that turns one text into the other.</p><span class="more">Compute diffs →</span></a>
<a class="card" href="CLEANUP.html"><span class="eyebrow">Readable</span><h3>Clean up diffs</h3><p>Turn a minimal diff into one a person can read, or one that is cheap for a program to store.</p><span class="more">Clean up →</span></a>
<a class="card" href="PATCHES.html"><span class="eyebrow">Store and send</span><h3>Patches</h3><p>Make patches, write them as text, read them back and apply them.</p><span class="more">Make patches →</span></a>
<a class="card" href="FUZZY_PATCHING.html"><span class="eyebrow">Best effort</span><h3>Patch changed text</h3><p>Apply a patch to a text that is not quite the one it was made from, and find out how and where each patch applied.</p><span class="more">Patch changed text →</span></a>
<a class="card" href="CHANGE_SETS.html"><span class="eyebrow">Anchor</span><h3>Change sets</h3><p>Edits anchored to a base text. Map positions and ranges through them, compose them, undo them.</p><span class="more">Use change sets →</span></a>
<a class="card" href="MERGE.html"><span class="eyebrow">Combine</span><h3>Merge texts</h3><p>Merge two edited versions of a text. Conflicts are reported, never resolved for you.</p><span class="more">Merge texts →</span></a>
<a class="card" href="RENDERING.html"><span class="eyebrow">Show</span><h3>Render diffs</h3><p>Hunks, line numbers and inline word changes for a UI, and unified diff text for tools.</p><span class="more">Render diffs →</span></a>
<a class="card" href="REVIEW.html"><span class="eyebrow">Review</span><h3>Review proposed changes</h3><p>Agents propose edits with their reasons; people accept, reject or rewrite them and see where every word came from.</p><span class="more">Review changes →</span></a>
</div>
</div>
</section>

<section class="band">
<div class="wrap split">
<div>
<h2>Patches that survive edits</h2>
<p class="lead">A patch carries a little context around each change and is applied by fuzzy matching, not by line number.</p>
<p>Make a patch from one version of a text and apply it to another version that someone has edited since. Each patch reports whether it applied exactly, fuzzily, partly or not at all, and where, so you know which changes were lost.</p>
</div>
<div>

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute(
    "The quick brown fox jumps over the lazy dog.",
    "The quick red fox jumps over the lazy dog.");

// Someone changed the end of the text in the meantime.
var result = patches.Apply("The quick brown fox jumps over the sleeping cat.");

Console.WriteLine(result.Text); // The quick red fox jumps over the sleeping cat.
Console.WriteLine(result.AllApplied); // True
```

</div>
</div>
</section>

<section>
<div class="wrap split">
<div>
<h2>Review what agents propose</h2>
<p class="lead">An agent describes its changes as text to find and replace, grouped by intent. Edits it cannot place are not guessed: they come back with feedback the agent can act on.</p>
<p>The reviewer decides per change or per intent, the brief checks what may and must not change, and the review report puts what needs attention first. Proposals survive changes to the text, and can be stored as JSON. <a href="REVIEW.html">Review proposed changes →</a></p>
</div>
<div>

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "The Buyer shall pay within 30 days. The Buyer may terminate.",
    [new Intent("i1", "Use the defined term Purchaser")],
    [new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All }]);

var reviewed = proposal.AcceptIntent("i1");
Console.WriteLine(reviewed.Apply());
// The Purchaser shall pay within 30 days. The Purchaser may terminate.
```

</div>
</div>
</section>

<section class="band">
<div class="wrap">
<h2>Decide on a page, not in code</h2>
<p class="lead">The <code>netdiff</code> command opens a review of any text file in your browser, on your own machine. Each change has its reason and its buttons beside it. <a href="CLI.html">The netdiff command →</a></p>
<div class="screenshot">
<img class="light" src="images/review-light.png" width="1200" height="760" loading="lazy" alt="The review page: the reasons on the left, a contract with its changes marked in the middle, and a card beside each change. The card of the chosen change has its reason and the buttons Accept, Reject, Rewrite and Ask for a revision.">
<img class="dark" src="images/review-dark.png" width="1200" height="760" loading="lazy" alt="The review page: the reasons on the left, a contract with its changes marked in the middle, and a card beside each change. The card of the chosen change has its reason and the buttons Accept, Reject, Rewrite and Ask for a revision.">
</div>
</div>
</section>
</div>
