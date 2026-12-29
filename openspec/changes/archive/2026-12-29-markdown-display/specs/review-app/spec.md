## MODIFIED Requirements

### Requirement: Changes in place
The page SHALL show the document with deleted and inserted text in place, and SHALL offer a view of the result.
Text of the document MUST be shown as text. The page MUST NOT interpret HTML in it, and MUST NOT run, load or open anything
the document names.

#### Scenario: Markup in the document
- **WHEN** the document contains `<script>alert(1)</script>`
- **THEN** the page shows those characters and runs nothing

#### Scenario: A hostile Markdown document
- **WHEN** a Markdown document contains a script, a `javascript:` link and an image from another site
- **THEN** the page runs and requests nothing, and shows the script as text, the text of the link and the description of the
  image

## ADDED Requirements

### Requirement: Render Markdown with its changes
The page SHALL show a Markdown document rendered, with headings, emphasis, lists, quotes, code and tables, and with every
change marked at its place: in place, side by side and in the result. It SHALL show added and removed blocks, list items
and table rows as such. The changes and their decisions MUST be the same as in the source.

#### Scenario: A number in a table
- **WHEN** a change replaces `4 hours` by `1 hour` in a cell of a table
- **THEN** the table is shown with rows and columns, and both texts are marked in that cell

#### Scenario: A row more
- **WHEN** a change adds a row to a table
- **THEN** the table shows that row, marked as added, and it can be selected and decided

#### Scenario: A change in a bold phrase
- **WHEN** a change replaces one word in `**Business Day**`
- **THEN** the deleted and the inserted word are both bold and marked, and no asterisks are shown

### Requirement: Never hide a change of the formatting
A change that cannot be shown completely in the rendered text SHALL be shown in the source of the block around it, with the
reason. When a document cannot be parsed, the page SHALL show its source and say so.

#### Scenario: A phrase becomes bold
- **WHEN** a change turns `5 days` into `**5 days**`
- **THEN** that paragraph shows its source, with the added asterisks marked, and the rest of the document is rendered

#### Scenario: Another address
- **WHEN** a change replaces only the address of a link
- **THEN** the paragraph shows its source, with both addresses marked

### Requirement: Choose rendered or source
For a Markdown document the page SHALL offer the rendered text and the source in every view, and SHALL open with the rendered
text. The selected change SHALL stay in view when a person switches, and
going to a change SHALL bring it well into view.

#### Scenario: Look at the source
- **WHEN** a person selects a change and chooses Source
- **THEN** the page shows every character of the document with the same change selected and in view

#### Scenario: Go to the next change
- **WHEN** a person goes to a change that is not in view
- **THEN** the change is shown in the middle of the view, unless the document starts or ends there

#### Scenario: Plain text
- **WHEN** the document is `notes.txt`
- **THEN** the page shows it as plain text and does not offer the choice
