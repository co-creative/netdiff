## ADDED Requirements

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
