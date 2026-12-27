## MODIFIED Requirements

### Requirement: Proposals round-trip through JSON
`ProposalJson.Serialize(Proposal proposal)` SHALL write a JSON document with `"format": "dmp.proposal/1"` and every part of the proposal: id, base text (with its spans when attributed), base hash, brief, intents, changes with state, origin and decision metadata, choice groups, unanchored edits and the anchor options. A document without the granularity of the anchor options, as 2.0 wrote it, SHALL be read as `Character`. `ProposalJson.Deserialize(string json, Func<string, IInvariant?>? invariantResolver = null)` SHALL read it back. Custom invariants SHALL be written by `Name` and resolved with `invariantResolver`; a name it cannot resolve SHALL become an invariant that reports `CheckFailed`, so a stored proposal always loads. Property names SHALL be camelCase and enums SHALL be strings.

#### Scenario: Round trip
- **WHEN** `ProposalJson.Deserialize(ProposalJson.Serialize(p))` is called for a proposal with decisions, choice groups, unanchored edits and a brief without custom invariants
- **THEN** the result equals `p`

#### Scenario: Unresolved invariant
- **WHEN** a proposal with the invariant `"no-new-parties"` is deserialized without a resolver
- **THEN** it loads, and `Review()` reports `CheckFailed` naming `"no-new-parties"`

#### Scenario: A document of 2.0
- **WHEN** a stored proposal without `anchorOptions.granularity` is loaded and an edit is corrected with `Reanchor`
- **THEN** the new change is narrowed to characters, like the ones it has
