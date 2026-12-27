# Rebasing and merging proposals

A review takes time, and the text does not wait: someone fixes a typo, another agent's proposal is applied, the document comes back from a colleague. `Proposal.Rebase` moves a proposal onto the new base, keeping every decision, and says what happened to each change. `Proposal.Merge` combines two proposals over the same base, such as those of two agents given the same task.

## Rebase

`Rebase(newBase)` diffs the old base and the new one and maps every change through the difference, with [`ChangeSet.MapThrough`](CHANGE_SETS.md). It returns a `RebaseResult`: the new `Proposal`, and for each change a `ChangeRebase` with its `Outcome`:

| Outcome | Meaning | State after |
|---|---|---|
| `Mapped` | The base changed elsewhere; the change moved with the text around it. | Unchanged. |
| `AlreadyApplied` | The new base already has exactly this change. | `AlreadyApplied` |
| `Reanchored` | The base changed where the change applies, but the text it replaces was found once elsewhere: it was moved. `Method` says how it was found. | Unchanged. |
| `Stale` | The base changed where the change applies and it could not be placed again. | `Stale` |

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay within 30 days. Late payment bears interest.",
    [new Intent("i1", "Rename"), new Intent("i2", "Longer term"), new Intent("i3", "Interest rate")],
    [
        new ProposedChange("c1", "i1", 4, 5, "Purchaser"),
        new ProposedChange("c2", "i2", 27, 2, "45"),
        new ProposedChange("c3", "i3", 49, 15, "bears interest at 4%."),
    ]).Accept("c1");

// Meanwhile, a colleague changed the base.
var result = proposal.Rebase("Note: The Buyer shall pay within 45 days. Late payment is charged.");

foreach (var change in result.Changes)
{
    Console.WriteLine($"{change.ChangeId}: {change.Outcome}");
}
// c1: Mapped
// c2: AlreadyApplied
// c3: Stale
Console.WriteLine(result.Proposal.Apply()); // Note: The Purchaser shall pay within 45 days. Late payment is charged.
Console.WriteLine(result.Proposal.GetChange("c1").State); // Accepted
```

A stale change keeps its replacement and gets `StaleRange`, where its text was in the old base. It can only be rejected: the reviewer sees it in the [review report](REVIEW_BRIEF.md#the-review-report) and decides whether to ask the agent again.

Re-anchoring looks for the text the change replaced, exactly, in the new base. It moves the change only when the text occurs once and the place is free, and can be turned off with `RebaseOptions.Reanchor`. Edits that did not anchor in the old base, and intent regions, are tried again on the new base. The brief's ranges are mapped too; a range whose text was deleted is removed and listed in `RemovedBriefRanges`, so the person can set the brief again.

### Options

| `RebaseOptions` | Default | Meaning |
|---|---|---|
| `Granularity` | `Character` | The granularity of the diff between the bases. |
| `AdjacentEditsConflict` | `false` | Whether a change of the base right next to a change makes it stale. Off: the person fixing the word next to a suggestion should not invalidate it. Two insertions at the same place always conflict. |
| `Reanchor` | `true` | Whether conflicting changes are looked for again. |

The diff between the bases has no time limit: a diff that gave up early would report changes that did not happen, and make changes stale for nothing. Its cost is that of [`Diff.Compute`](DIFFS.md) on the two bases, which grows with the size of what changed. For a large rewrite, pass the editor's `ChangeSet` (below), or a coarser `Granularity`: on a 1 MB base with its middle third rewritten, a rebase of 10,000 changes took 58 ms at `Line` and 936 ms at `Word` granularity ([Performance](PERFORMANCE.md#review)).

### Rebase with the editor's changes

An editor knows exactly what changed; a diff only guesses. When you have the edits as a `ChangeSet`, pass it: `Rebase(newBase, baseChanges)`. It must turn the old base into the new one; otherwise `Rebase` throws `ArgumentException`.

```csharp
using Net.Code.DiffMatchPatch;
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "The Buyer shall pay within 30 days.",
    [new Intent("i1", "Longer term")],
    [new ProposedChange("c1", "i1", 27, 2, "45")]);

var edits = ChangeSet.Create(35, [new TextEdit(0, 3, "Each")]);
var result = proposal.Rebase(edits.Apply(proposal.Base), edits);

Console.WriteLine(result.Proposal.Preview()); // Each Buyer shall pay within 45 days.
```

## Provenance across rounds

When the base is an `AttributedText`, such as the rendered text of an earlier round, the rebased base keeps its spans, and the text the base gained is marked `ExternalOrigin`: the final text still says which round, which change and which person wrote each part, and which parts came from outside the review.

## Merge proposals

`Merge(other)` combines two proposals over the same base. Both must have the same `BaseHash`, and their ids must differ. The answers of two agents number their intents, changes and edits alike, so give one of them its own prefix with `WithIdPrefix`: `c1` becomes `b-c1`, and the feedback for the agents names `b-e1`. The result keeps this proposal's id and has:

- the intents and changes of both, with their decisions, and the edits of both that did not anchor;
- the changes that both proposed (same place, same replacement) once; the other proposal's copies are in `Duplicates`;
- overlapping changes of the two proposals in a choice group, an existing one or a new one with the key `"merge-1"`, `"merge-2"`, ...: the reviewer chooses between them. Their accepted and modified decisions are reset, because there is now a choice to make;
- the union of both briefs.

```csharp
using Net.Code.DiffMatchPatch.Review;

const string contract = "The Buyer shall pay within 30 days.";

var first = Proposal.FromEdits(contract, [new Intent("i1", "Longer term")], [new AgentEdit("i1", "30 days", "45 days")]);
var second = Proposal.FromEdits(contract,
    [new Intent("i1", "Longer term"), new Intent("i2", "Rename")],
    [new AgentEdit("i1", "30 days", "60 days"), new AgentEdit("i2", "Buyer", "Purchaser")]);

var merged = first.Merge(second.WithIdPrefix("b-")).Proposal;

var group = merged.ChoiceGroups[0];
Console.WriteLine($"{group.Key}: {string.Join(", ", group.ChangeIds)}"); // merge-1: c1, b-c2
Console.WriteLine(merged.Choose("b-c2").AcceptIntent("b-i2").Apply()); // The Purchaser shall pay within 60 days.
```
