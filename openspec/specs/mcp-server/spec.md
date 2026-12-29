# mcp-server Specification

## Purpose
Lets agents propose, revise and explain changes to documents through the Model Context Protocol, and read what the person decided.

## Requirements

### Requirement: Tools for an agent
`netdiff mcp` SHALL offer `propose`, `revise`, `explain` and `status` over standard input and output, each returning the
JSON of the command of the same operation. Edits SHALL be text to find and replace, never positions.

#### Scenario: An ambiguous edit
- **WHEN** `propose` is called with an edit whose text occurs twice
- **THEN** the result lists that edit with its candidate places and how to correct it, and the other edits are placed

### Requirement: A proposing agent does not decide
The server for proposing agents MUST NOT offer a way to accept, reject, modify or apply a change, or to change a brief, and its results MUST
NOT contain the address of a review page.

#### Scenario: The list of tools
- **WHEN** a client lists the tools, with any options of the server
- **THEN** none of them decides, applies or changes a brief

### Requirement: The proposer is recorded
With `--as <name>` the server SHALL record that name as the producer of every intent it stores. A producer in the agent's
input MUST be ignored; without `--as` the producer SHALL be empty.

#### Scenario: An agent claims another name
- **WHEN** a server started with `--as drafter` gets an intent with the producer `legal-check`
- **THEN** the stored intent has the producer `drafter`

### Requirement: Writing is allowed explicitly
Without `--allow-write` the server MUST NOT write any file, and results SHALL say that nothing was stored. With it, the
server SHALL write proposal files only, never a document.

#### Scenario: Dry run
- **WHEN** `propose` is called without `--allow-write`
- **THEN** the result has the report and feedback, says nothing was stored, and no file was created

### Requirement: Keep a review in progress
`propose` and `explain` MUST fail when a proposal is stored for the document, and SHALL name `revise`.

#### Scenario: Propose twice
- **WHEN** `propose` is called for a document whose review has decisions
- **THEN** the call returns an error and the stored proposal is unchanged

### Requirement: Read the outcome
`status` SHALL return the state of each intent and change with the reviewer's comments, the open requests, the unanchored
edits, and whether the document still matches the proposal.

#### Scenario: A request for the agent
- **WHEN** the person asked for a softer wording of `i2`
- **THEN** `status` returns that request, with the comment and the current text of its changes

### Requirement: Explain differences
`explain` SHALL take two files and the agent's reasons with the edits they cover, and SHALL report the differences that no
reason covers and the reasons that match no difference.

#### Scenario: A hidden change
- **WHEN** the files differ in a term and an amount, and the agent explains only the term
- **THEN** the amount is reported as unexplained

### Requirement: Confined to folders
The server SHALL read and write only under the folders given with `--root`, by default its working directory, after
resolving `..` and links. Results SHALL be at most 32 KiB, with a count of what was left out.

#### Scenario: A link that leads outside
- **WHEN** a path under the root is a link to a file outside it
- **THEN** the call returns an error that names the allowed roots, and nothing is read

### Requirement: An answer states its reason
`revise` SHALL take intents beside the edits. It MUST refuse an answer about an intent that is not among them, change
nothing, and say that the reason is needed, new or the same. It MUST NOT ask for a reason that cannot change because part of the
intent is decided, for a change without an intent, or for a corrected edit. The producer rule of `--as` SHALL apply.

#### Scenario: The agent forgets the reason
- **WHEN** `revise` answers the request for `i2` with edits only
- **THEN** the call returns an error that names `i2` and its current reason, and the request is still open

#### Scenario: The agent updates the reason
- **WHEN** `revise` answers the request for `i2` with edits and a new description
- **THEN** the change and the description of `i2` are both replaced, in one step
