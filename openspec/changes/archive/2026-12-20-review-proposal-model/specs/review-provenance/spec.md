## ADDED Requirements

Examples use the base text `"The Buyer shall pay within 30 days."` and the changes `c1` ((4, 5) → `"Purchaser"`, intent `i1`) and `c2` ((27, 2) → `"45"`, intent `i2`) of proposal `p` from the review-proposal capability.

### Requirement: Rendered text says where every character came from
`AttributedText` SHALL be an immutable type with `Text` and `Spans`, an `ImmutableArray<AttributedSpan>` of `Start`, `Length` and `Origin`. The spans SHALL be ordered, SHALL not overlap, SHALL cover `Text` exactly and SHALL not be empty; adjacent spans with equal origins SHALL be combined (base spans only when their base offsets are contiguous). `SpanOrigin` SHALL be one of:
- `BaseOrigin(int BaseStart)`: text of the base the attribution started from (the first round's base, or this proposal's base when it is a plain string), at that offset;
- `ChangeOrigin(string ProposalId, string ChangeId, string? IntentId, ChangeState State, DecisionMetadata? Decision)`: text a change produced;
- `ExternalOrigin`: text that entered through a rebase (the person's own edits) into a base that was attributed.

`Proposal.Render` (review-proposal) SHALL produce these spans in the same pass that builds the text.

#### Scenario: Accepted change
- **WHEN** `p.Accept("c1").Render(PendingPolicy.AsBase)` is called
- **THEN** `Text` is `"The Purchaser shall pay within 30 days."` and the spans are (0, 4, base 0), (4, 9, change `c1` of `p`, `Accepted`) and (13, 26, base 9)

#### Scenario: Preview
- **WHEN** `p.Accept("c1").Render(PendingPolicy.AsProposed)` is called
- **THEN** the spans are (0, 4, base 0), (4, 9, `c1`), (13, 18, base 9), (31, 2, `c2`, `Pending`) and (33, 6, base 29)

#### Scenario: Spans cover the text
- **WHEN** any proposal is rendered with any policy
- **THEN** the spans' lengths add up to `Text.Length`, each starts where the previous one ends, and none is empty

### Requirement: Provenance carries across rounds
Every factory of `Proposal` SHALL accept an `AttributedText` as base as well as a string; a string base SHALL be treated as one span with `BaseOrigin(0)`. When a proposal's base is attributed, rendering SHALL keep the origin of each base character from the base's spans (so a character a change of round one produced keeps that `ChangeOrigin`), and SHALL give text from the proposal's own changes their `ChangeOrigin`. `AttributedText.Origins` SHALL list the distinct non-base origins in text order.

#### Scenario: Round two keeps round one's origins
- **WHEN** `a = p.Accept("c1").Render(PendingPolicy.AsBase)`, a proposal `q` over `a` changes (31, 2) to `"60"` as change `k1`, and `q.Accept("k1").Render(PendingPolicy.AsBase)` is called
- **THEN** `Text` is `"The Purchaser shall pay within 60 days."`, the span (4, 9) has the origin `c1` of `p`, and the span (31, 2) has the origin `k1` of `q`

#### Scenario: The person's edits during rebase
- **WHEN** `q` over the attributed text `a` is rebased onto `"Today, " + a.Text` and rendered
- **THEN** the span (0, 7) has `ExternalOrigin` and the span of `"Purchaser"` still has the origin `c1` of `p`

### Requirement: Decision metadata is opaque to the library
`DecisionMetadata` SHALL be an immutable record with optional `Actor`, `At` (`DateTimeOffset?`), `Comment` and `Properties` (`ImmutableDictionary<string, string>`). The library SHALL store it on the decided changes, copy it into `ChangeOrigin`, serialize it, and never interpret it.

#### Scenario: Who accepted
- **WHEN** `p.Accept("c1", new DecisionMetadata(Actor: "reviewer-1", Comment: "Defined term"))` is rendered
- **THEN** the origin of the span (4, 9) carries that metadata
