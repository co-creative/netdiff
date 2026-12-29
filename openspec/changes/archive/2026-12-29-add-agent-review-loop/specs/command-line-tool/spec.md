## ADDED Requirements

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
