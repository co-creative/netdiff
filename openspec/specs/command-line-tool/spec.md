# command-line-tool Specification

## Purpose
The `netdiff` command: opens, reports and applies the review of a text document from a shell or a script.

## Requirements

### Requirement: Open a review
`netdiff review <document>` SHALL open the proposal stored as `<document>.proposal.json`. `netdiff review <document>
<other>` SHALL create that proposal from the differences between the two files. It MUST NOT replace a stored proposal
unless `--force` is given. It SHALL print the page's address, and open the browser unless `--no-open` is given.

#### Scenario: Two versions
- **WHEN** `netdiff review contract.md returned.md` runs and there is no stored proposal
- **THEN** every difference is a pending change, and accepting all of them gives the text of `returned.md`

#### Scenario: Existing decisions
- **WHEN** the same command runs and `contract.md.proposal.json` exists
- **THEN** it fails with exit code 2, names the file and `--force`, and changes nothing

### Requirement: Report a review
`netdiff show <document>` SHALL print the review report, items that require attention first, and with `--json` the same
information as one JSON object. It SHALL report whether the document still matches the proposal. The exit code SHALL be 0
when nothing is pending or requires attention, and 1 otherwise. An accepted change that only lacks a reason SHALL be
listed and MUST NOT count as requiring attention; every other warning on an accepted change still counts.

#### Scenario: A gate in CI
- **WHEN** `netdiff show contract.md --json` runs on a proposal with a pending intent
- **THEN** it prints JSON that names the intent, and the exit code is 1

#### Scenario: Two files, everything decided
- **WHEN** every difference of a review of two files is accepted or rejected, and `netdiff show contract.md` runs
- **THEN** the exit code is 0, and the accepted differences are listed as accepted without a reason

#### Scenario: An accepted change breaks the brief
- **WHEN** an accepted change is in a protected range of the brief
- **THEN** it requires attention, and the exit code is 1

### Requirement: Apply a review
`netdiff apply <document>` SHALL write the document with the accepted changes, or write to `--output <file>`. It MUST
refuse, writing nothing, when the document does not match the proposal's base, and when changes are pending unless
`--partial` is given, which leaves pending changes out.

#### Scenario: Pending changes
- **WHEN** `netdiff apply contract.md` runs and one change is pending
- **THEN** the exit code is 1, the pending change is named, and the document is unchanged

#### Scenario: The document changed
- **WHEN** the document was edited after the proposal was made
- **THEN** the exit code is 1, the message says to rebase in `netdiff review`, and the document is unchanged

### Requirement: Keep what was not changed
Writing a document SHALL keep its encoding, its byte order mark and the line endings of unchanged text. A file that
cannot be decoded MUST be refused, naming `--encoding`.

#### Scenario: A Windows file
- **WHEN** a UTF-8 file with a byte order mark and CRLF line endings is applied with one accepted change
- **THEN** only the bytes of that change differ

### Requirement: Predictable errors
A wrong argument, a missing or unreadable file and an invalid proposal SHALL give exit code 2 and one message on standard
error. Results SHALL go to standard output.

#### Scenario: No proposal
- **WHEN** `netdiff show notes.md` runs without `notes.md.proposal.json`
- **THEN** the exit code is 2 and the message names the file it looked for

### Requirement: Propose from the command line
`netdiff propose <document>`, `netdiff revise <document>` and `netdiff explain <document> <other>` SHALL read an agent's
intents and edits as JSON from `--edits <file>` or standard input, store the proposal beside the document and print the
report and feedback, with `--json` as one JSON object. The exit code SHALL be 1 when an edit was not placed. `propose` and
`explain` MUST NOT replace a stored proposal unless `--force` is given. `--as <name>` SHALL set the producer, as for the
MCP server.

#### Scenario: From a script
- **WHEN** an agent's JSON is piped to `netdiff propose contract.md` and every edit is placed
- **THEN** `contract.md.proposal.json` exists, the document is unchanged, and the exit code is 0

### Requirement: Line endings of edits
When every line ending of the document is CRLF, line feeds in an agent's edits SHALL be read as CRLF.

#### Scenario: A multi-line edit
- **WHEN** an edit with `\n` in its replacement is proposed for a CRLF document, accepted and applied
- **THEN** every line ending of the document is still CRLF

### Requirement: Recognise the format
`netdiff review` SHALL treat a document whose name ends in `.md` or `.markdown`, in any case, as Markdown and any other as
plain text, unless `--format markdown` or `--format text` is given. The format MUST only change how the page looks, not the
changes, the stored proposal or what is applied.

#### Scenario: By name
- **WHEN** `netdiff review CONTRACT.MD` runs
- **THEN** the page shows the document as Markdown

#### Scenario: An exception
- **WHEN** `netdiff review contract.md --format text` runs
- **THEN** the page shows plain text and does not offer a rendered text

#### Scenario: An unknown format
- **WHEN** `netdiff review contract.md --format html` runs
- **THEN** the exit code is 2 and the message names the formats

### Requirement: Revise with a reason
`netdiff revise` SHALL read the intents from the same JSON as the edits and follow the rules of the MCP tool. `netdiff show`
SHALL list the earlier reasons of an intent, also in its JSON.

#### Scenario: Show what the reason was
- **WHEN** the reason of `i2` was replaced once and `netdiff show --json` is run
- **THEN** `i2` has the new description and one earlier reason
