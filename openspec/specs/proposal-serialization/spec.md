# proposal-serialization Specification

## Purpose
TBD - created by archiving change review-proposal-model. Update Purpose after archive.

## Requirements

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

### Requirement: Stored proposals are verified on load
`Deserialize` SHALL throw `InvalidDataException` when the base hash does not match the base text, and `NotSupportedException` when the format's major version is higher than the library supports. It SHALL read documents of the same major version with unknown properties, ignoring them. Invalid structure (overlapping changes, unknown ids) SHALL throw `InvalidDataException` with the JSON path.

#### Scenario: Tampered base
- **WHEN** a serialized proposal's base text is edited without updating its hash, and it is deserialized
- **THEN** it throws `InvalidDataException`

#### Scenario: Newer format
- **WHEN** a document with `"format": "dmp.proposal/2"` is deserialized
- **THEN** it throws `NotSupportedException`

### Requirement: Agent output is parsed leniently
`AgentEditJson.Parse(string json)` SHALL read an agent's document, `{ "intents": [...], "edits": [...] }` or a bare array of edits, and return an `AgentEditParseResult` with the `Intents`, the `Edits` that are valid and `Errors`, each with the JSON path and a message. It SHALL NOT throw for agent mistakes: a document that is not JSON SHALL give one error and no edits, and an invalid item SHALL be skipped with an error while the other items are read. `occurrence` SHALL be `"one"`, `"all"` or a positive integer n meaning `Nth(n)`.

#### Scenario: One bad edit among good ones
- **WHEN** a document with three edits, the second without `find`, is parsed
- **THEN** `Edits` has the first and third, and `Errors` has one error with path `$.edits[1]`

#### Scenario: Not JSON
- **WHEN** `"Sure! Here are the edits:"` is parsed
- **THEN** `Edits` is empty and `Errors` has one error

### Requirement: A JSON Schema for agent tools
`AgentEditJson.Schema` SHALL be a JSON Schema (draft 2020-12) of the document `Parse` reads, with a description on every property, usable as the input schema of an LLM tool definition. Every document valid under the schema SHALL parse without errors. `AnchorReport.ToFeedbackJson()` SHALL write the unanchored edits and their candidates as JSON for agents that take structured feedback.

#### Scenario: Schema and parser agree
- **WHEN** documents generated from the schema (test corpus) are parsed
- **THEN** none gives errors

### Requirement: Serialization works with trimming and native AOT
Serialization SHALL use a source-generated `JsonSerializerContext` and no reflection-based serialization. The `net10.0` build SHALL set `IsTrimmable` and `IsAotCompatible` and produce no trim or AOT warnings.

#### Scenario: AOT publish
- **WHEN** a test application that serializes and parses proposals is published with `PublishAot`
- **THEN** the publish reports no trim or AOT warnings from the library, and the application's round trip succeeds
