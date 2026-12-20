# Briefs and the review report

A reviewer should read the exceptions, not the whole diff. The brief says what the person asked for in terms the proposal can check: which parts of the text may change, which must not, and what must stay as it is. `Proposal.Review()` checks every change against the brief and returns a report that lists what needs attention first and the routine changes last.

## The brief

A `Brief` has four kinds of rules. `Proposal.WithBrief` sets it; `Brief.Empty`, the default, checks nothing.

| Rule | Meaning | Violation |
|---|---|---|
| `Scope` | Ranges of the base that may change. Empty: the whole base. | `OutOfScope`: a change lies outside every range. |
| `Protect` | Ranges of the base that must not change. | `Protected`: a change touches one. |
| `Preserve` | `PreservePattern`s, regular expressions whose matches must stay as they are: amounts, dates, defined terms, placeholders. | `PatternChanged`: a change removes, alters or introduces a match. |
| `Invariants` | Checks you write, as `IInvariant`s (below). | `Invariant`, with your message. |

Ranges are `TextRange(Start, Length)` values in the base. A change that only touches a scope range at its end, such as an insertion right after it, counts as inside it.

The rules check the changes that are not rejected, superseded or stale: what the text would become if the pending changes were accepted.

```csharp
using Net.Code.DiffMatchPatch.Review;

const string contract = "1. Parties: Acme Ltd.\n2. Payment: within 30 days.\n";

var proposal = Proposal.FromEdits(
    contract,
    [new Intent("i1", "Tidy up")],
    [
        new AgentEdit("i1", "Acme Ltd.", "Acme Limited."),
        new AgentEdit("i1", "within 30 days", "within thirty days"),
    ])
    .WithBrief(Brief.Empty with
    {
        Protect = [new TextRange(0, 21)],
        Preserve = [new PreservePattern("amounts and terms", @"\d+")],
    });

foreach (var violation in proposal.Review().Violations)
{
    Console.WriteLine($"{violation.Kind} ({violation.RuleName}): {violation.Message}");
}
// Protected (protect): The change 'c1' at line 1, column 19 changes the protected text "1. Parties: Acme Ltd.".
// PatternChanged (amounts and terms): The change 'c2' at line 2, column 20 changes or introduces a match of the preserved pattern 'amounts and terms'.
```

A pattern is matched with a time limit, `BriefOptions.RegexTimeout` (1 second by default), given to `Review(options)`.

## Invariants

An `IInvariant` checks what the built-in rules cannot: no new parties, every heading still numbered, the JSON still valid. It has a `Name` and a `Check` method that gets an `InvariantContext`, with the `Proposal`, the `Changes` it checks and the `Preview` of the text, and returns `InvariantViolation`s naming the changes at fault:

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromChanges(
    "Fee: 100 EUR.",
    [new Intent("i1", "Raise the fee")],
    [new ProposedChange("c1", "i1", 5, 3, "-20")])
    .WithBrief(Brief.Empty with { Invariants = [new NoNegativeAmounts()] });

var violation = proposal.Review().Violations[0];
Console.WriteLine($"{violation.Kind}: {violation.Message} ({string.Join(", ", violation.ChangeIds)})");
// Invariant: Amounts must not be negative. (c1)

sealed class NoNegativeAmounts : IInvariant
{
    public string Name => "no-negative-amounts";

    public IEnumerable<InvariantViolation> Check(InvariantContext context)
        => context.Changes
            .Where(change => change.NewText.StartsWith('-'))
            .Select(change => new InvariantViolation(change.Id, "Amounts must not be negative."));
}
```

A rule that cannot be evaluated does not stop the review: a pattern that times out, or an invariant that throws, returns `null` or names a change the proposal does not have, becomes a `CheckFailed` violation.

[Stored proposals](REVIEW.md#storing-a-proposal) keep invariants by name. Pass `ProposalJson.Deserialize` a resolver that turns a name back into an invariant; a name it does not know becomes an invariant that reports `CheckFailed`, so the proposal still loads.

## The review report

`Review()` returns a `ReviewReport`. Its `Items` are in groups, in this order, and within a group in base order:

| Group | Kinds | Why |
|---|---|---|
| 1. Broken rules | `Protected`, `OutOfScope`, `PatternChanged`, `Invariant`, `CheckFailed` | The proposal does something the person said it must not. |
| 2. Unexplained changes | `Unclaimed`, `OutsideIntentRegion` | A change no claim of the agent explains, or outside the regions its intent claims. |
| 3. What did not happen | `UnrealisedClaim`, `UnanchoredEdit`, `UnanchoredRegion` | The agent said it would do something, and it did not happen. |
| 4. Changes that lost their place | `Stale` | The base changed under the change. |
| 5. Uncertain places | `Fuzzy`, `WhitespaceNormalized` | The change was placed by a method other than exact. |
| 6. The rest | `Pending` | Pending changes with nothing to flag, in the order of their intents. |

A change appears once, in the first group that flags it. Each `ReviewItem` has its `Kind`, the `ChangeIds`, the `EditId` or `IntentId` where there is one, a `Message`, and for group 1 the `Violation`. `RequiresAttention` is `true` when there are items in groups 1 to 5, and `Counts` gives the number of items of each kind.

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "The Buyer shall pay\nwithin 30 days. The Buyer may terminate.",
    [new Intent("i1", "Longer payment term"), new Intent("i2", "Rename")],
    [
        new AgentEdit("i1", "pay within 30 days", "pay within 45 days"),
        new AgentEdit("i2", "Buyer", "Purchaser"),
        new AgentEdit("i2", "Seller", "Supplier"),
    ]);

var report = proposal.Review();
Console.WriteLine(report.RequiresAttention); // True
foreach (var item in report.Items)
{
    Console.WriteLine($"{item.Kind}: {item.Message}");
}
// UnanchoredEdit: The edit 'e2' was not applied: ambiguous.
// UnanchoredEdit: The edit 'e3' was not applied: not found.
// WhitespaceNormalized: The change 'c1' at line 1, column 20 was anchored with white space normalised; check the white space of its replacement.
```

The report is computed from the proposal each time; deciding changes and calling `Review()` again gives the new state.
